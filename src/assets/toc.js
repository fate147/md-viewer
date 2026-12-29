// 目录侧栏（toc.js）：卷/章树渲染 + 点击跳转 + 滚动同步高亮。
// 数据唯一来源 = reader.js 的 MDV.outlineTree()（specs/40-功能域/00-阅读渲染与长文档.md 「大纲索引唯一数据源」）：
// 本文件不解析标题、不重算 slug，只消费索引。
// 显示策略（specs/30-数据与契约/01-配置字段.md 「目录侧栏配置」）：toc_mode=auto → 书卷显示、文档隐藏；
// 用户手动切换后不被下一次 auto 判定覆盖（逃生阀）。
(function () {
  "use strict";
  var MDV = (window.MDV = window.MDV || {});
  var el = null;          // #toc
  var bodyEl = null;      // #toc-list
  var emptyEl = null;     // #toc-empty
  var visible = false;
  var manual = null;      // 用户手动覆盖三态：true=显示(粘性) / false=隐藏(仅当前模式) / null=无覆盖
  var tocMode = "auto";   // auto|always|never（Python 经 setTocMode 下发，specs/30-数据与契约/01-配置字段.md 「目录侧栏配置」）
  var configHide = false; // 配置里显式 toc_visible=false（无手动覆盖时持久关闭，直到用户再次切换）
  var _lastLayout = null; // 上次排版模式，用于「手动隐藏仅当前模式」复位
  var _rows = [];      // 扁平化行（卷/章）
  var _renderedOutline = null;  // reader 在切文档或重建大纲时换数组，重测位置时只更新坐标
  var _visibleItems = new Map();
  var _winFrom = 0;    // 当前窗口化的可见范围
  var _winTo = 0;
  var _lastActiveId = null;   // 上次高亮的 id（避免重复动 DOM）
  var _activeEl = null;       // 当前高亮元素
  var _rowIndex = null;       // id → 行号 缓存
  var _rowIndexLen = -1;
  var _winRedrawn = false;    // 窗口刚重绘，需补打高亮      // 用户手动覆盖：true/false/null

  // v2：旧键 mdv.toc.manual 在 2026-11-02 之前会被启动下发误写成 "1"
  // （见 specs/30-数据与契约/01-配置字段.md「启动下发 ≠ 用户手动」），导致文档模式也永远显示目录。
  // 换键名让被污染的旧值自然失效，并在 initToc 里顺手清除。
  var LS_KEY = "mdv.toc.manual.v2";
  var LS_LEGACY = "mdv.toc.manual";

  // 计划 2.3（2026-11-01）：条目超过阈值时**只渲染可见窗口**，不再整表放弃。
  // 旧实现 >400 项直接不显示，导致 400–2000 项的长篇完全没有目录；
  // 现改为窗口化：固定行高 + 顶部/底部空白占位，只建视口内的行。
  // 实测 3955 项整表重建 234ms，窗口化后为个位数毫秒。
  var TOC_MAX_ITEMS = 200;     // 超过此数启用窗口化（计划原值 200）
  var TOC_ROW_H = 36;          // 单行高度（2026-11-05 对齐 .toc-item: 36px 固定高）
  var DOC_TOC_MIN = 6;         // 文档模式自动显示目录的大纲条目阈值（specs/30-数据与契约/01-配置字段.md 「目录侧栏配置」）
  var _userScrolledAt = 0;     // 用户最近一次手动滚目录的时间戳
  var USER_GRACE_MS = 1200;    // 此窗口内不因正文滚动而强行把目录拉回

  function loadManual() {
    try {
      var v = localStorage.getItem(LS_KEY);
      return v === null ? null : v === "1";
    } catch (e) { return null; }
  }
  function saveManual(v) {
    try {
      if (v === null) localStorage.removeItem(LS_KEY);
      else localStorage.setItem(LS_KEY, v ? "1" : "0");
    } catch (e) {}
  }

  MDV.initToc = function (tocEl) {
    el = tocEl;
    bodyEl = el.querySelector("#toc-list");
    emptyEl = el.querySelector("#toc-empty");
    // 清掉可能被污染的旧键（一次性迁移）
    try { localStorage.removeItem(LS_LEGACY); } catch (e) {}
    manual = loadManual();

    // 点击跳转（事件委托，避免每次重建都挂监听）
    bodyEl.addEventListener("click", function (e) {
      var item = e.target.closest("[data-id]");
      if (!item) return;
      item.focus();
      var id = item.getAttribute("data-id");
      if (id) MDV.scrollToHeading(id);
    });

    // 键盘（列表项是 button，方向键在渲染行之间移动焦点）
    bodyEl.addEventListener("keydown", function (e) {
      var items = Array.prototype.slice.call(bodyEl.querySelectorAll(".toc-item"));
      if (!items.length) return;
      var i = items.indexOf(document.activeElement);
      var move = function (n) {
        i = (i < 0 ? 0 : i + n);
        i = Math.max(0, Math.min(items.length - 1, i));
        items[i].focus();
      };
      if (e.key === "ArrowDown") { e.preventDefault(); move(1); }
      else if (e.key === "ArrowUp") { e.preventDefault(); move(-1); }
      else if (e.key === "Home") { e.preventDefault(); items[0].focus(); }
      else if (e.key === "End") { e.preventDefault(); items[items.length - 1].focus(); }
    });

    // 侧栏自身滚动 → 重算窗口化可见范围（计划 2.3）
    var wraf = 0;
    el.addEventListener("scroll", function () {
      // 用户手动滚动目录：记录时间，grace 窗口内不让正文滚动把它拉回
      _userScrolledAt = Date.now();
      if (wraf) return;
      wraf = requestAnimationFrame(function () {
        wraf = 0;
        if (_rows.length > TOC_MAX_ITEMS) windowize();
        syncActive(true);
      });
    }, { passive: true });

    // 滚动同步：rAF 节流
    var raf = 0;
    function onScroll() {
      if (raf) return;
      raf = requestAnimationFrame(function () {
        raf = 0;
        syncActive();
        if (MDV.emitSection) MDV.emitSection();
      });
    }
    var reader = document.getElementById("reader");
    if (reader) reader.addEventListener("scroll", onScroll, { passive: true });
  };

  // 大纲条目数（两个分支共用）
  function outlineCount() {
    MDV.ensureOutline();
    var n = (MDV.outline && MDV.outline.length) || 0;
    if (!n) {
      var reader = document.getElementById("reader");
      n = reader ? reader.querySelectorAll("h1,h2,h3,h4,h5,h6").length : 0;
    }
    return n;
  }

  // 是否应显示（手动三态 > toc_mode(always/never) > auto，specs/30-数据与契约/01-配置字段.md 「目录侧栏配置」）
  function shouldShow(layout) {
    if (manual !== null) return manual;   // 手动覆盖优先（显示粘性 / 隐藏仅当前模式）
    if (tocMode === "always") return true;
    if (tocMode === "never") return false;
    if (configHide) return false;         // 配置显式 toc_visible=false 持久关闭
    // 无大纲时不常驻空目录（提示"无目录"仅在手动打开时出现）
    var n = outlineCount();
    if (!n) return false;
    if (layout === "note") return false;
    if (document.body.classList.contains("chrome-native")) {
      // 自动打开时给右侧抽屉留够空间。手动打开仍可在任意窗口覆盖。
      var reader = document.getElementById("reader");
      var sample = reader.querySelector(".plain-text, :scope > :not(.md-block), .md-block > *");
      var drawer = parseFloat(getComputedStyle(el).width);
      var width = layout === "doc" ? 1200 : sample ? sample.getBoundingClientRect().width : reader.clientWidth;
      if (reader.clientWidth < width + 2 * (drawer + 16)) return false;
    }
    if (layout === "book") return true;
    return n >= DOC_TOC_MIN;
  }

  // hidden 决定最终显示状态，退场期间 inert 立即释放键鼠交互。
  function displayToc(show) {
    var changed = visible !== show;
    visible = show;
    el.inert = !show;
    el.hidden = !show;
    if (changed && MDV.onTocVisibilityChanged) MDV.onTocVisibilityChanged();
    if (show) { render(); syncActive(); }
    return show;
  }

  window.addEventListener("resize", function () {
    if (el && manual === null && tocMode === "auto" && !el.parentElement.hidden) {
      var reader = document.getElementById("reader");
      if (reader.clientWidth) MDV.refreshToc(reader.dataset.layout);
    }
  });

  MDV.refreshToc = function (layout) {
    if (!el) return;
    if (el.parentElement.hidden) return displayToc(false);
    // 手动「隐藏」只作用于当前排版模式：模式切换时复位为无覆盖（「目录侧栏配置」）
    if (_lastLayout !== null && _lastLayout !== layout && manual === false) {
      manual = null;
      saveManual(null);
    }
    _lastLayout = layout;
    displayToc(shouldShow(layout));
  };

  // 下行入口（specs/30-数据与契约/00-桥协议.md 「目录下行方法」）：只承载显示/隐藏状态
  // 启动初始化（2026-11-02）：只设「给定初始状态」，**不写 manual**。
  // 修前 defect：启动时下发 toc_visible=true 会走 setTocVisible(true)，
  // 把 manual 置 true 并写 localStorage —— 而 manual=true 会让 shouldShow()
  // 直接返回 true、跳过 auto 判定，于是文档模式也永远显示目录，且状态被持久化。
  MDV.initTocVisible = function (defaultVisible) {
    var reader = document.getElementById("reader");
    var layout = reader && reader.dataset.layout;
    _lastLayout = layout;
    // 无手动覆盖时，配置显式 false 记为持久关闭；startup 下发 true 不粘性（交 auto/toc_mode）
    configHide = (manual === null && defaultVisible === false);
    return displayToc(shouldShow(layout));
  };

  // 下发目录显示模式 auto|always|never（2026-11-02，specs/30-数据与契约/01-配置字段.md 「目录侧栏配置」）
  // clearManual=true 用于「用户从菜单选择模式」：清除 manual/configHide 覆盖，使所选模式立即生效；
  // 启动下发用 false（保留 localStorage 里的手动偏好）。
  MDV.setTocMode = function (mode, clearManual) {
    tocMode = (mode === "always" || mode === "never") ? mode : "auto";
    if (clearManual) { manual = null; configHide = false; saveManual(null); }
    if (!el) return tocMode;
    var reader = document.getElementById("reader");
    var layout = reader && reader.dataset.layout;
    displayToc(!el.parentElement.hidden && shouldShow(layout));
    return tocMode;
  };

  // 用户手动切换（菜单 / Ctrl+Shift+O）—— 只有这里才写 manual + localStorage
  MDV.setTocVisible = function (on) {
    manual = !!on;               // true=显示(粘性) / false=隐藏(仅当前模式)，均持久化
    configHide = false;          // 用户手动切换优先于配置默认
    saveManual(manual);
    var reader = document.getElementById("reader");
    var layout = reader && reader.dataset.layout;
    _lastLayout = layout;        // 记录当前模式，避免同模式的 refreshToc 误复位
    return displayToc(manual);
  };

  MDV.isTocVisible = function () { return visible; };
  MDV.tocRule = function () { return tocMode; };

  // 菜单/面板态文案（app.js 的「当前：…」只读行消费）
  MDV.tocStateLabel = function () {
    if (manual !== null) return manual ? "显示（手动）" : "隐藏（手动）";
    if (tocMode === "always") return "显示（始终）";
    if (tocMode === "never") return "隐藏（始终）";
    if (configHide) return "隐藏（配置默认）";
    return "自动（书卷 / 长文档显示）";
  };

  function render() {
    // 抽屉反复开合与坐标重测可复用同一批行，不中断活动项的焦点与动画。
    if (_renderedOutline === MDV.outline && MDV._outlineMeasured) {
      if (_rows.length > TOC_MAX_ITEMS) windowize();
      return;
    }
    var tree = MDV.outlineTree();
    _renderedOutline = MDV.outline;
    // 内容已换：使 id→行号缓存失效（2026-11-02 修 BUG-2：此前只在行数变化时失效，
    // 切到行数相同的另一文档会沿用旧映射，导致目录高亮丢失）
    _rowIndex = null;
    _rowIndexLen = -1;
    // 清空节点后即使可见范围未变，也必须重建长目录的首个可见窗口。
    _winFrom = _winTo = 0;
    _activeEl = null;

    if (!tree.length) {
      bodyEl.replaceChildren();
      _visibleItems.clear();
      emptyEl.hidden = false;
      emptyEl.textContent = "无目录";
      _rows = [];
      return;
    }
    emptyEl.hidden = true;

    // 扁平化为行（卷 → 其子章），窗口化与全量渲染共用这一份
    _rows = [];
    for (var i = 0; i < tree.length; i++) {
      var node = tree[i];
      if (node.type === "volume" || node.type === "pseudo") {
        _rows.push({ node: node, isVol: true });
        for (var j = 0; j < (node.children || []).length; j++) {
          _rows.push({ node: node.children[j], isVol: false });
        }
      } else {
        _rows.push({ node: node, isVol: false });
      }
    }

    if (_rows.length <= TOC_MAX_ITEMS) {
      renderRange(0, _rows.length);   // 短目录：整表渲染
    } else {
      windowize();                    // 长目录：只渲染可见窗
    }
    _winRedrawn = true;              // DOM 已重建：强制下一次 syncActive 重新打高亮（renderActiveReader 会连调两次 refreshToc）
  }

  // 只渲染 [from, to) 行，前后用等高占位撑出滚动范围
  function renderRange(from, to) {
    var fragment = document.createDocumentFragment();
    var focusId = bodyEl.contains(document.activeElement) ? document.activeElement.dataset.id : null;
    _visibleItems.clear();
    if (from > 0) {
      var padTop = document.createElement("div");
      padTop.className = "toc-pad";
      padTop.style.height = (from * TOC_ROW_H) + "px";
      fragment.appendChild(padTop);
    }
    for (var i = from; i < to; i++) {
      var row = nodeRow(_rows[i].node, _rows[i].isVol);
      fragment.appendChild(row);
      if (row.dataset.id) _visibleItems.set(row.dataset.id, row);
    }
    if (to < _rows.length) {
      var padBot = document.createElement("div");
      padBot.className = "toc-pad";
      padBot.style.height = ((_rows.length - to) * TOC_ROW_H) + "px";
      fragment.appendChild(padBot);
    }
    bodyEl.replaceChildren(fragment);
    if (focusId && _visibleItems.has(focusId)) _visibleItems.get(focusId).focus({ preventScroll: true });
  }

  // 按侧栏滚动位置计算可见窗（上下各预渲染 20 行）
  function windowize() {
    var vh = el.clientHeight || 600;
    // 刚换文档时滚动条可能还在旧目录的末尾。先按新行数限定可见范围。
    var top = Math.max(0, Math.min(el.scrollTop, _rows.length * TOC_ROW_H - vh));
    var first = Math.floor(top / TOC_ROW_H);
    var last = Math.ceil((top + vh) / TOC_ROW_H);
    var buffer = 20;
    // 比较可见行与已预渲染的窗口，滚过半个缓冲区才补下一批。
    if (_winTo > _winFrom &&
        (_winFrom === 0 || first >= _winFrom + buffer / 2) &&
        (_winTo === _rows.length || last <= _winTo - buffer / 2)) return;
    var start = Math.max(0, first - buffer);
    var end = Math.min(_rows.length, last + buffer);
    renderRange(start, end);
    _winFrom = start;
    _winTo = end;
    _winRedrawn = true;
  }

  function nodeRow(node, isVol) {
    var d = document.createElement("button");
    d.type = "button";
    d.className = "toc-item " + (isVol ? "toc-vol" : "toc-chap");
    d.setAttribute("role", "treeitem");
    d.setAttribute("aria-selected", "false");
    if (node.id) d.dataset.id = node.id;
    var t = document.createElement("span");
    t.className = "toc-text";
    t.textContent = node.text || "";
    d.appendChild(t);
    if (node.chars) {
      var c = document.createElement("span");
      c.className = "toc-count";
      c.textContent = fmtChars(node.chars);
      d.appendChild(c);
    }
    return d;
  }

  function fmtChars(n) {
    if (n >= 10000) return (n / 10000).toFixed(1) + "万";
    if (n >= 1000) return (n / 1000).toFixed(1) + "千";
    return String(n);
  }

  // 当前章高亮（数据取 MDV.currentSection，与状态栏同源）
// 2026-11-02 性能：滚动时每帧都跑，原实现三处全量开销：
  //   · 遍历 _rows 找目标行（256+ 条）
  //   · querySelectorAll + 对每个节点 classList.toggle
  //   · 无条件 getBoundingClientRect（触发布局）
  // 现改为：① id→行号 映射缓存；② 只有当前章变了才动 DOM；③ 需要跟随时才读布局。
  function syncActive(fromSidebar) {
    if (!visible) return;
    var sec = MDV.currentSection();
    var wantId = sec.chapterId || sec.volumeId || null;
    // 首屏没有滚动到任何章节时，默认高亮第一章（否则目录看起来“没有选中”）
    if (!wantId && _rows.length) {
      for (var k = 0; k < _rows.length; k++) {
        if (!_rows[k].isVol) { wantId = _rows[k].node.id; break; }
      }
      if (!wantId) wantId = _rows[0].node.id;
    }
    if (!wantId) return;

    // 当前章没变：仅当窗口刚重绘过，才需要补一次高亮
    if (wantId === _lastActiveId && !_winRedrawn) return;
    _lastActiveId = wantId;
    _winRedrawn = false;

    var userBusy = fromSidebar || (Date.now() - _userScrolledAt < USER_GRACE_MS);

    // ① id→行号 缓存（_rows 变化时重建）
    if (_rowIndex === null || _rowIndexLen !== _rows.length) {
      _rowIndex = Object.create(null);
      for (var i = 0; i < _rows.length; i++) {
        var nid = _rows[i].node.id;
        if (nid && _rowIndex[nid] === undefined) _rowIndex[nid] = i;
      }
      _rowIndexLen = _rows.length;
    }
    var targetRow = _rowIndex[wantId];
    if (targetRow === undefined) return;

    // ② 长目录：目标不在窗口内才滚动 + 重绘
    if (_rows.length > TOC_MAX_ITEMS && !userBusy) {
      var vh = el.clientHeight || 600;
      var rowTop = targetRow * TOC_ROW_H;
      if (rowTop < el.scrollTop || rowTop + TOC_ROW_H > el.scrollTop + vh) {
        el.scrollTop = Math.max(0, rowTop - Math.floor(vh / 2));
        windowize();
        _winRedrawn = true;
      }
    }

    // ③ 只改变化的项，不遍历全部节点
    if (_activeEl) {
      _activeEl.classList.remove("active");
      _activeEl.setAttribute("aria-selected", "false");
    }
    _activeEl = _visibleItems.get(wantId) || null;
    if (_activeEl) {
      _activeEl.classList.add("active");
      _activeEl.setAttribute("aria-selected", "true");
    }

    if (_activeEl && !userBusy) {
      var r = _activeEl.getBoundingClientRect();
      var pr = el.getBoundingClientRect();
      if (r.top < pr.top || r.bottom > pr.bottom) {
        _activeEl.scrollIntoView({ block: "nearest" });
      }
    }
  }
})();
