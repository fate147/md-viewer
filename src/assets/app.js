// 单页客户端（app.js）：桥协议 + 标签 + 编辑/阅读切换。
//
// WinUI 经 WebView2 调 window.__app.*。标题栏状态即时推送，
// 完整 __drain() 保留按序取业务事件和统计的职责。
(function () {
  "use strict";
  var C = window.MDVC;
  var MDV = window.MDV;
  window.__app = MDV;

  var editorHost = document.getElementById("editor-host");
  var readerEl = document.getElementById("reader");
  var tabbar = document.getElementById("tabbar");
  var tocEl = document.getElementById("toc");
  var stackEl = document.getElementById("stack");
  var startEl = document.getElementById("start");
  var startRecentEl = document.getElementById("start-recent");
  var helpEl = document.getElementById("help");
  var helpListEl = document.getElementById("help-list");
  var helpCloseBtn = document.getElementById("help-close");
  var statusMidEl = document.getElementById("status-mid");
  var modeChipEl = document.getElementById("mode-chip");
  var SHORTCUTS = window.MDV_SHORTCUTS || [];
  MDV.initReader(readerEl);
  MDV.initToc(tocEl);

  // ---------------- 状态 ----------------
  // docs: id(tab 对象身份) -> {st, dirty, rev, baseDir, name, editorScroll, readerScroll}
  var state = {
    docs: new Map(),
    activeId: null,
    mode: "reader",        // "reader" | "editor"
    readingMode: "auto",   // 新标签的兼容默认
    pendingId: null,
    pendingMeta: null,
    pending: "",           // 分块接收缓冲
    events: [],
    statsStale: true,
    renderedRev: { id: null, rev: -1 }, // 阅读区 DOM 当前归属（单值，「阅读层渲染归属」）
  };

  // 业务消息不等下一帧，状态栏随绘制合并。没有变化时不访问桥。
  var businessPending = false, displayPending = false, sectionStale = false;
  function pushEvent(ev) {
    state.events.push(ev);
    if (businessPending || !window.chrome || !window.chrome.webview) return;
    businessPending = true;
    queueMicrotask(function () {
      businessPending = false;
      if (state.events.length) window.chrome.webview.postMessage(window.__drain(false, true));
    });
  }

  function scheduleDisplay(stats) {
    if (stats) state.statsStale = true;
    if (displayPending || !window.chrome || !window.chrome.webview) return;
    displayPending = true;
    requestAnimationFrame(function () {
      displayPending = false;
      if (state.activeId != null) window.chrome.webview.postMessage(window.__drain());
    });
  }

  MDV.emitSection = function () {
    if (state.mode !== "reader") return;
    sectionStale = true;
    scheduleDisplay(false);
  };

  function onEditorUpdate(u) {
    var d = state.docs.get(state.activeId);
    if (!d || !d.st) return;
    d.st = u.state;
    if (u.docChanged) {
      d.dirty = true;
      d.rev++;
      d.docMode = undefined;
      d.detectedLayout = null;
      if (d.stats) adjustStats(d.stats, u);
      MDV.dropParseCache(d);
      pushEvent({ type: "docChanged", id: state.activeId, rev: d.rev });
      renderTabDots();
    }
    if (u.docChanged || u.selectionSet) scheduleDisplay(true);
  }

  function docText(id) {
    var d = state.docs.get(id);
    if (!d) return "";
    // specs/40-功能域/00-阅读渲染与长文档.md 「大文档文本权威与按需编辑态」：大文档不建 EditorState，文本权威退回原始字符串
    return d.st ? d.st.doc.toString() : (d.raw || "");
  }

  function docLength(id) {
    var d = state.docs.get(id);
    if (!d) return 0;
    return d.st ? d.st.doc.length : (d.raw || "").length;
  }

  // 大文档按需建编辑态（「大文档文本权威与按需编辑态」）：真正要编辑时才为整篇建 EditorState
  function ensureState(d) {
    if (!MDV.view) MDV.createEditor(editorHost, onEditorUpdate);
    if (!d.st) {
      d.st = MDV.stateFromDoc(d.raw || "");
      d.raw = null;
      if (d.stats) d.stats.chars = d.st.doc.length;
    }
    return d.st;
  }

  function saveView() {
    var d = state.docs.get(state.activeId);
    if (!d) return;
    if (state.mode === "editor" && MDV.view) {
      d.st = MDV.view.state;
      d.editorScroll = MDV.view.scrollDOM.scrollTop;
    } else d.readerScroll = readerEl.scrollTop;
  }

  // ---------------- 模式切换（F2：同页显隐互换，无导航） ----------------
  function swapVisibility(mode) {
    // 用 hidden 属性而不是 class：元素初始态就是 hidden 属性（app.html）
    editorHost.hidden = mode !== "editor";
    readerEl.hidden = mode !== "reader";
    updateModeChip();
    scheduleHeaderState();
    sectionStale = mode === "reader";
    scheduleDisplay(true);
  }

  // 超大书卷禁止进编辑态（specs/40-功能域/00-阅读渲染与长文档.md 「超大书卷禁止进入编辑态」，2026-11-02）
  // 实测：776K 字符小说切到编辑态，第二次要 636ms —— CodeMirror 首次真正
  // 布局全部 10690 行的固有开销（锚点 2ms、setState 1ms，均已排除）。
  // 小说模式下编辑需求低，直接拒绝比卡 0.6 秒更好。
  var F2_EDIT_MAX_CHARS = 200000;
  // 绝对上限（specs/40-功能域/00-阅读渲染与长文档.md 「超大书卷禁止进入编辑态」，2026-11-24）：任何排版模式都拒绝。
  // 「大文档文本权威与按需编辑态」 之后大文档平时不建 EditorState，若文档模式下放行，按一次 F2
  // 就要为 300 万字符以上建状态 —— 8M 字符实测线性外推是秒级卡死。
  var F2_EDIT_HARD_CHARS = 3000000;

  function tooLargeForEditor() {
    var d = state.docs.get(state.activeId);
    if (!d) return false;
    var len = docLength(state.activeId);
    if (len > F2_EDIT_HARD_CHARS) return true;
    if (len <= F2_EDIT_MAX_CHARS) return false;
    if (d.docMode === undefined)
      d.docMode = d.kind === "markdown" && MDV.detectDocMode(docText(state.activeId));
    return !d.docMode;
  }

  // 统一「进入编辑态」入口：F2/菜单/查找替换等所有入口都必须过 「超大书卷禁止进入编辑态」 守卫，
  // 禁止个别入口直接 setMode("editor") 绕过超大书卷限制（2026-11-02 修 BUG-1：
  // 修前 runCmd("find") 走 setMode("editor") 绕过守卫，776K 小说 Ctrl+F 实测卡 ~875ms）。
  function enterEditor() {
    var d0 = state.docs.get(state.activeId);
    if (!d0 || (d0.kind !== "markdown" && d0.kind !== "text")) {
      pushEvent({ type: "toast", text: "该文件类型不支持编辑" });
      return false;                        // specs/40-功能域/04-多格式文件查看.md 「编辑与写盘护栏」
    }
    if (tooLargeForEditor()) {
      pushEvent({ type: "toast", text: "文档过大，暂不支持编辑（" +
        Math.round(docLength(state.activeId) / 10000) + " 万字）" });
      return false;
    }
    ensureState(state.docs.get(state.activeId));   // 「大文档文本权威与按需编辑态」：此时才建编辑态
    setMode("editor");
    return true;
  }

  MDV.toggleMode = function (target) {
    // 标题栏指定目标，F2 和命令面板不带目标。被拒绝时不预先移动选中块。
    if (target === state.mode) return;
    if (state.mode === "reader") enterEditor();
    else setMode("reader");
  };

  function setMode(mode) {
    var d = state.docs.get(state.activeId);
    if (!d) return;
    var leaving = state.mode;
    saveView();

    if (mode === "reader") {
      if (readerShows(state.activeId, d.rev)) {
        applyReadingClass();
        readerEl.scrollTop = d.readerScroll;
      } else {
        renderActiveReader(leaving === "editor");
      }
    } else {
      // 「大文档文本权威与按需编辑态」：大文档的 EditorState 是进编辑态的这一刻才建的，必须装进视图
      MDV.view.setState(ensureState(d));
      var line = readerShows(state.activeId, d.rev) ? MDV.anchorLineFromReader(docText(state.activeId)) : 1;
      var l = MDV.view.state.doc.line(Math.min(line, MDV.view.state.doc.lines));
      MDV.view.dispatch({ selection: { anchor: l.from }, scrollIntoView: true });
      swapVisibility(mode);
      readerEl.scrollTop = 0;
      MDV.view.focus();
      state.mode = mode;
      return;
    }
    swapVisibility(mode);
    state.mode = mode;
  }

  // ---------------- 阅读区渲染归属（「阅读层渲染归属」） ----------------
  // 阅读区全局只有一份 DOM，渲染别的标签会覆盖它——所以「谁在显示」必须记在
  // 「区」上（单值），不能记在「标签」上（per-tab Map 会留下假账）。
  function readerShows(id, rev) {
    return state.renderedRev.id === id && state.renderedRev.rev === rev;
  }

  MDV.readerDocument = function () { return state.docs.get(state.activeId); };

  function renderActiveReader(fromEditor) {
    var id = state.activeId, d = state.docs.get(id);
    if (!d) return;
    var text = docText(id);
    applyReadingClass(true, text);
    if (d.kind === "text") MDV.renderPlain(text, d.baseDir);
    else MDV.renderReader(text, d.baseDir);
    var owner = state.renderedRev = { id: id, rev: d.rev };
    MDV.refreshToc(readerEl.dataset.layout);
    if (fromEditor && d.st) {
      var line = d.st.doc.lineAt(d.st.selection.main.head).number - 1;
      MDV.anchorReaderFromEditor(text, line);
    }
    requestAnimationFrame(function () {
      if (owner !== state.renderedRev || id !== state.activeId) return;
      MDV.remeasureOutline();
      MDV.refreshToc(readerEl.dataset.layout);
    });
  }

  // 只有完整收到当前标签的所有分片后，才替换活动视图。
  MDV.openDoc = function (id, meta) {
    state.pendingId = id;
    state.pendingMeta = meta || {};
    state.pending = "";
  };

  MDV.pushChunk = function (s) { state.pending += s; };

  MDV.commitDoc = function (id) {
    var meta = state.pendingMeta, raw = state.pending;
    if (state.pendingId !== id || !meta || meta.length !== raw.length || state.docs.has(id)) return false;
    saveView();
    var d = {
      st: null, raw: raw, kind: meta.kind, path: meta.path || "", size: meta.size || 0,
      stats: null, docMode: undefined, dirty: false, rev: 0,
      readingMode: meta.readingMode || state.readingMode, detectedLayout: null,
      baseDir: meta.baseDir || "", name: meta.name || "", editorScroll: 0, readerScroll: 0
    };
    state.pending = "";
    state.pendingId = state.pendingMeta = null;
    state.docs.set(id, d);
    state.activeId = id;
    uiMeta.readingMode = d.readingMode;
    state.mode = "reader";
    if (raw.length) {
      swapVisibility("reader");
      renderActiveReader(false);
      readerEl.scrollTop = 0;
    } else enterEditor();
    return true;
  };

  MDV.setDirty = function (id, dirty, rev) {
    var d = state.docs.get(id);
    if (!d || d.rev !== rev) return false;
    d.dirty = dirty;
    renderTabDots();
    return true;
  };

  MDV.setReadingMode = function (mode, id) {
    if (!["auto", "note", "book", "article", "doc"].includes(mode)) return;
    if (id == null) { state.readingMode = mode; return; }
    var d = state.docs.get(id);
    if (!d) return;
    d.readingMode = mode;
    if (state.activeId !== id) return;
    uiMeta.readingMode = mode;
    if (state.mode === "reader") MDV.reflow(readerEl, () => applyReadingClass());
    scheduleHeaderState();
  };

  function applyReadingClass(deferToc, text) {
    var d = state.docs.get(state.activeId);
    if (!d) return;
    var layout = d.readingMode;
    if (layout === "auto") {
      if (!d.detectedLayout)
        d.detectedLayout = MDV.detectLayout(text == null ? docText(state.activeId) : text, d.kind, d.name);
      layout = d.detectedLayout;
    }
    readerEl.dataset.layout = layout;
    readerEl.classList.toggle("doc-mode", layout === "doc");
    if (!deferToc) MDV.refreshToc(layout);
  }

  MDV.setFont = function (size, family) {
    var root = document.documentElement.style;
    root.setProperty("--ed-size", size + "px");
    root.setProperty("--ed-font", family + ', "Microsoft YaHei UI", serif');
  };

  MDV.setTheme = function (vars) {
    var root = document.documentElement;
    for (var k in vars) {
      if (k === "__hljs") root.setAttribute("data-hljs", vars[k]);
      else root.style.setProperty(k, vars[k]);
    }
  };

  // 纯文本（复制 / 导出纯文本的唯一实现，specs/40-功能域/02「纯文本规则唯一」）
  MDV.toPlainText = function (md) {
    var d = document.createElement("div");
    d.innerHTML = (window.marked ? marked.parse(md || "") : (md || ""));
    return d.textContent || "";
  };

  // 导出 HTML：以已渲染的阅读区 DOM 为准（slug / 表格包裹 / hljs 与阅读层同源）
  MDV.buildExportHtml = function (cssText) {
    var reader = document.getElementById("reader");
    var body = reader ? reader.innerHTML : "";
    var title = document.title || "MD Viewer";
    return "<!DOCTYPE html>\n<html lang=\"zh-CN\">\n<head>\n<meta charset=\"utf-8\">\n<title>" +
      title + "</title>\n<style>\n" + (cssText || "") + "\n</style>\n</head>\n<body class=\"md-body\">\n" +
      body + "\n</body>\n</html>\n";
  };

  // 手动显示/隐藏目录（写 localStorage 逃生阀，见 specs/30-数据与契约/01-配置字段.md 「目录侧栏配置」）
  MDV.toggleToc = function () {
    if (!state.docs.has(state.activeId)) return false;
    var on = !MDV.isTocVisible();
    // 原生壳下为覆盖式抽屉，正文宽度不变。此时回跳标题会把章中位置拉回章首。
    var reflow = !document.body.classList.contains("chrome-native");
    var sec = reflow && MDV.currentSection ? MDV.currentSection() : null;
    var anchorId = sec && (sec.chapterId || sec.volumeId);
    MDV.setTocVisible(on);
    pushEvent({ type: "tocToggle", visible: on });
    // 位置保锚：列宽变化后正文换行，像素 scrollTop 不再对应原内容——
    // 切换后用 MDV.scrollToHeading 回到同一标题（specs/40-功能域/01-编辑双态.md 「阅读层渲染归属」 语义延伸）。
    if (anchorId) {
      requestAnimationFrame(function () { MDV.scrollToHeading(anchorId); });
    }
    if (typeof renderMenus === "function") renderMenus();
    return on;
  };

  MDV.runCmd = function (name) {
    if (name === "toggleMode") return MDV.toggleMode();
    if (name === "find" && state.mode !== "editor" && !enterEditor()) return;
    var v = MDV.view;
    if (!v || state.mode !== "editor" || !state.docs.has(state.activeId)) return;
    switch (name) {
      case "undo": C.undo(v); break;
      case "redo": C.redo(v); break;
      case "selectAll":
        v.dispatch({ selection: { anchor: 0, head: v.state.doc.length } });
        break;
      case "cut":
        var s = v.state.selection.main;
        var t = v.state.sliceDoc(s.from, s.to);
        if (s.from !== s.to) {
          pushEvent({ type: "clipboardSet", text: t });
          v.dispatch(v.state.replaceSelection(""));
        }
        break;
      case "copy":
        var s2 = v.state.selection.main;
        if (s2.from !== s2.to) {
          pushEvent({ type: "clipboardSet",
                      text: v.state.sliceDoc(s2.from, s2.to) });
        }
        break;
      case "paste":
        pushEvent({ type: "clipboardGet" });
        break;
      case "find":
        C.openSearchPanel(v);
        break;
      case "closeSearch": C.closeSearchPanel(v); break;
    }
  };

  MDV.insertText = function (text) {
    // 只在编辑态插入；大文档（无 EditorState）先按需建状态，避免误改别的标签
    if (state.mode !== "editor") return;
    var d = state.docs.get(state.activeId);
    if (!d || (d.kind !== "markdown" && d.kind !== "text")) return;
    ensureState(d);
    MDV.view.dispatch(MDV.view.state.replaceSelection(text || ""));
  };

  // ---------------- 标签条 / 开始页 ----------------
  var _tabsShownOnce = false;
  function basename(p) {
    if (!p) return "未命名";
    var norm = String(p).replace(/\\/g, "/");
    var i = norm.lastIndexOf("/");
    return i >= 0 && i < norm.length - 1 ? norm.slice(i + 1) : norm;
  }
  function updateModeChip() {
    if (!modeChipEl) return;
    var hasDoc = !!(state.activeId != null && state.docs.has(state.activeId));
    modeChipEl.hidden = !hasDoc;
    if (!hasDoc) return;
    modeChipEl.textContent = state.mode === "editor" ? "编辑" : "阅读";
    modeChipEl.classList.toggle("mode-editing", state.mode === "editor");
  }
  function renderStartRecent() {
    if (!startRecentEl) return;
    var recents = Array.isArray(uiMeta.recent) ? uiMeta.recent.slice(0, 10) : [];
    startRecentEl.innerHTML = "";
    if (!recents.length) {
      var empty = document.createElement("div");
      empty.className = "start-recent-empty";
      empty.textContent = "还没有最近文件";
      startRecentEl.appendChild(empty);
      return;
    }
    recents.forEach(function (p) {
      var b = document.createElement("button");
      b.type = "button";
      b.className = "start-recent-item";
      b.title = String(p);
      var name = document.createElement("span"); name.className = "start-recent-name";
      name.textContent = basename(p);
      var full = document.createElement("span"); full.className = "start-recent-path";
      full.textContent = String(p);
      b.appendChild(name); b.appendChild(full);
      b.addEventListener("click", function () { pushEvent({ type: "openRecent", path: String(p) }); });
      startRecentEl.appendChild(b);
    });
  }
  function showStart() {
    if (startEl) startEl.hidden = false;
    if (stackEl) stackEl.hidden = true;
    if (tabbar) tabbar.hidden = true;
    if (tocEl) MDV.refreshToc(readerEl.dataset.layout);
    renderStartRecent();
    updateModeChip();
  }
  function hideStart() {
    if (startEl) startEl.hidden = true;
    if (stackEl) stackEl.hidden = false;
    if (tocEl) { /* 目录的显隐由 refreshToc/initTocVisible 接管 */ }
    updateModeChip();
  }
  MDV.setTabs = function (list) {
    // 同步 docs：Python 关掉的标签连缓冲一起丢
    var ids = {};
    list.forEach(function (t) { ids[t.id] = true; });
    Array.from(state.docs.keys()).forEach(function (id) {
      if (!ids[id]) {
        var closing = state.docs.get(id);
        MDV.dropParseCache(closing);
        if (MDV.view && MDV.view.state === closing.st) MDV.view.setState(MDV.stateFromDoc(""));
        state.docs.delete(id);
        if (state.renderedRev.id === id) {
          state.renderedRev = { id: null, rev: -1 };
          MDV.clearReader();
        }
      }
    });
    tabbar.innerHTML = "";

    if (!list.length) {
      showStart();
      if (state.activeId !== null) state.activeId = null;
      return;
    }

    hideStart();
    var wasHidden = tabbar.hidden;
    tabbar.hidden = false;
    if (wasHidden && !_tabsShownOnce && list.length < 2) {
      // 标签条首次出现：只动标签条自身，不碰阅读区高度
      tabbar.classList.add("mdv-tabin");
      _tabsShownOnce = true;
      window.setTimeout(function () { tabbar.classList.remove("mdv-tabin"); }, 200);
    }
    list.forEach(function (t) {
      var el = document.createElement("div");
      el.className = "tab";
      el.dataset.id = t.id;
      el.tabIndex = t.id === state.activeId ? 0 : -1;
      el.setAttribute("role", "tab");
      el.setAttribute("aria-selected", String(t.id === state.activeId));
      if (t.id === state.activeId) el.classList.add("active");

      var dot = document.createElement("span"); dot.className = "dot"; dot.setAttribute("aria-hidden", "true");
      var title = document.createElement("span");
      title.className = "tab-title"; title.textContent = t.name;
      var close = document.createElement("button");
      close.type = "button";
      close.className = "tab-close"; close.textContent = "×";
      close.title = "关闭（Ctrl+W / Delete）";
      close.setAttribute("aria-label", "关闭 " + t.name);
      el.appendChild(dot); el.appendChild(title); el.appendChild(close);

      el.addEventListener("click", function (e) {
        if (e.target === close) return;      // 关闭按钮不作为「切换」的冒泡
        if (t.id !== state.activeId) pushEvent({ type: "selectTab", id: t.id });
      });
      el.addEventListener("auxclick", function (e) {
        if (e.button === 1) pushEvent({ type: "closeTab", id: t.id });
      });
      el.addEventListener("keydown", function (e) {
        if (e.target === close) return;
        if (e.key === "Enter" || e.key === " ") { e.preventDefault(); pushEvent({ type: "selectTab", id: t.id }); }
        else if (e.key === "Delete") { e.preventDefault(); pushEvent({ type: "closeTab", id: t.id }); }
      });
      close.addEventListener("click", function (e) {
        e.stopPropagation();
        pushEvent({ type: "closeTab", id: t.id });
      });
      close.addEventListener("keydown", function (e) {
        if (e.key === "Enter" || e.key === " ") return;   // 让原生 click 发生
        if (e.key === "Delete" || e.key === "Escape") { e.preventDefault(); el.focus(); }
      });
      tabbar.appendChild(el);
    });
    renderTabDots();
    if (state.activeId !== null && !state.docs.has(state.activeId)) {
      state.activeId = null;
    }
    // 先完成关闭对账，壳侧选定接替标签并装载后再显式激活。
    updateModeChip();
  };

  MDV.activateTab = function (id) {
    if (state.docs.has(id)) switchActive(id);
  };

  function switchActive(id) {
    if (state.activeId === id) return;
    var d = state.docs.get(id);
    if (!d) return;
    saveView();
    state.activeId = id;
    uiMeta.readingMode = d.readingMode;
    // 共享视图只能挂接本标签的编辑缓冲。尚未编辑的标签先以阅读态显示。
    if (state.mode === "editor" && d.st) {
      MDV.view.setState(d.st);
      MDV.view.scrollDOM.scrollTop = d.editorScroll;
      swapVisibility("editor");
    } else {
      state.mode = "reader";
      swapVisibility("reader");
      renderActiveReader(false);
      readerEl.scrollTop = d.readerScroll;
    }
    Array.from(tabbar.children).forEach(function (el) {
      var selected = +el.dataset.id === id;
      el.classList.toggle("active", selected);
      el.setAttribute("aria-selected", String(selected));
      el.tabIndex = selected ? 0 : -1;
    });
  }

  function renderTabDots() {
    Array.from(tabbar.children).forEach(function (el) {
      var d = state.docs.get(+el.dataset.id);
      el.classList.toggle("dirty", !!(d && d.dirty));
    });
  }

  // ---------------- 全局快捷键（焦点在 webview 时 Tk 收不到） ----------------
  document.addEventListener("keydown", function (e) {
    if (e.defaultPrevented) return;      // CM 已处理（如 F2/Ctrl+F）
    var mod = e.ctrlKey || e.metaKey;
    if (e.key === "F2") { e.preventDefault(); MDV.toggleMode(); return; }
    if (!mod) return;
    var k = e.key.toLowerCase();
    if (k === "k") { e.preventDefault(); if (typeof openPalette === "function") openPalette(); return; }
    if ((k === "arrowleft" || k === "arrowright") && state.mode === "reader") {
      e.preventDefault();
      MDV.jumpChapter(k === "arrowright" ? 1 : -1);
      return;
    }
    if (k === "o" && e.shiftKey && e.ctrlKey) { e.preventDefault(); MDV.toggleToc(); return; }
    if (k === "s") { e.preventDefault(); pushEvent({ type: e.shiftKey ? "saveAs" : "save" }); }
    else if (k === "o") { e.preventDefault(); pushEvent({ type: "open" }); }
    else if (k === "n") { e.preventDefault(); pushEvent({ type: "new" }); }
    else if (k === "q") { e.preventDefault(); pushEvent({ type: "quit" }); }
    else if (k === "p" && e.shiftKey) { e.preventDefault(); pushEvent({ type: "exportHtml" }); }
    else if (k === "h") { e.preventDefault(); MDV.runCmd("find"); }
    else if (k === "f") { e.preventDefault(); MDV.runCmd("find"); }
    else if (k === "w") { e.preventDefault(); var act = state.activeId; if (act != null) pushEvent({ type: "closeTab", id: act }); return; }
  });

  // ---------------- 统计 ----------------
  function computeStats() {
    var d = state.docs.get(state.activeId);
    if (!d) return null;
    if (!d.stats) {
      var text = docText(state.activeId);
      if (!d.st && d.kind === "text" && MDV.isChunked()) {
        // 按原文绝对偏移跨块断词。换文档时停止，避免后台标签争用阅读帧。
        var progress = d.statsProgress || { start: 0, words: 0 };
        var until = performance.now() + 6;
        do {
          var end = Math.min(text.length, progress.start + 65536);
          progress.words += countWords(text, progress.start, end);
          progress.start = end;
        } while (progress.start < text.length && performance.now() < until);
        if (progress.start < text.length) {
          d.statsProgress = progress;
          scheduleDisplay(true);
          return null;
        }
        d.stats = { chars: text.length, words: progress.words };
        d.statsProgress = null;
        sectionStale = true;
      } else {
        d.stats = { chars: text.length, words: countWords(text, 0, text.length) };
      }
    }
    var line = 1, col = 1;
    if (d.st && state.mode === "editor") {
      var head = d.st.selection.main.head;
      var ln = d.st.doc.lineAt(head);
      line = ln.number;
      col = head - ln.from + 1;
    }
    return { chars: d.stats.chars, words: d.stats.words, line: line, col: col };
  }

  // 汉字按字计，连续英文、数字、下划线、连字符与单引号只在词首计一次。
  function latin(c) {
    return c >= 65 && c <= 90 || c >= 97 && c <= 122 || c >= 48 && c <= 57 ||
      c === 95 || c === 39 || c === 45;
  }

  function countWords(s, start, end) {
    var count = 0, prev = latin(s.charCodeAt(start - 1));
    for (var i = start; i < end; i++) {
      var c = s.charCodeAt(i), word = latin(c);
      if ((word && !prev) || (c >= 0x2e80 && c <= 0x9fff) || (c >= 0xf900 && c <= 0xfaff)) count++;
      prev = word;
    }
    return count;
  }

  function changedWords(doc, from, to) {
    // 右侧首字符可能因合并或拆词改变归属，左侧字符只作上下文。
    var left = Math.max(0, from - 1);
    var s = doc.sliceString(left, Math.min(doc.length, to + 1));
    return countWords(s, from - left, s.length);
  }

  function adjustStats(stats, update) {
    update.changes.iterChangedRanges(function (a, b, c, d) {
      stats.words += changedWords(update.state.doc, c, d) - changedWords(update.startState.doc, a, b);
    });
    stats.chars = update.state.doc.length;
  }

  // 诊断用（只读）：当前活动文档的装载元数据（specs/40-功能域/04-多格式文件查看.md 验证用）
  MDV.debugDoc = function () {
    var d = state.docs.get(state.activeId);
    if (!d) return null;
    return {
      kind: d.kind, name: d.name, size: d.size,
      rawLen: (d.raw || "").length,
      stLen: d.st ? d.st.doc.length : 0,
      mode: state.mode,
      readerFirstTag: (readerEl.firstElementChild || {}).className || "",
    };
  };

  // 同一次切换可能同时改变模式和目录，等同步更新完成后只推送一次。
  var headerPending = false;
  function scheduleHeaderState() {
    if (headerPending || !window.chrome || !window.chrome.webview) return;
    headerPending = true;
    queueMicrotask(function () {
      headerPending = false;
      if (state.activeId != null) window.chrome.webview.postMessage(window.__drain(true));
    });
  }
  MDV.onTocVisibilityChanged = scheduleHeaderState;

  window.__drain = function (headerOnly, eventsOnly) {
    var out = {
      mode: state.mode,
      activeId: state.activeId,
      layout: readerEl.dataset.layout,
      tocVisible: MDV.isTocVisible(),
      events: [],
      stats: null,
    };
    if (headerOnly) return JSON.stringify(out);
    var d = state.docs.get(state.activeId);
    out.dirty = d ? d.dirty : false;
    out.events = state.events;
    out.section = null;
    state.events = [];
    if (eventsOnly) return JSON.stringify(out);
    if (state.statsStale && d) {
      state.statsStale = false;
      out.stats = computeStats();
    }
    if (sectionStale && state.mode === "reader" && d) {
      sectionStale = false;
      var s = MDV.currentSection ? MDV.currentSection() : null;
      if (s) out.section = s;
    }
    return JSON.stringify(out);
  };

  // 文本拉取（保存/关闭确认用）：按 id 取任意标签内容，无需切走当前视图
  window.__getTextMeta = function (id) {
    var d = state.docs.get(id);
    return d ? JSON.stringify({ len: docLength(id), rev: d.rev }) : null;
  };

  window.__getTextChunk = function (id, start, end, rev) {
    var d = state.docs.get(id);
    if (!d || d.rev !== rev) return null;
    var s = d.st ? d.st.doc.sliceString(start, end) : d.raw.slice(start, end);
    if (end < docLength(id) && /[\uD800-\uDBFF]$/.test(s)) s = s.slice(0, -1);
    return s;  // WebView2 会序列化返回值，不再对正文做双重转义。
  };

  // ================= 应用外壳：菜单栏 + 状态栏（第一期，specs/60-视觉与排版/00-视觉总则.md 外壳视觉法）=================
  var menubarEl = document.getElementById("menubar");
  var statusLeftEl = document.getElementById("status-left");
  var statusRightEl = document.getElementById("status-right");
  var uiMeta = { chrome: "custom", themes: [], theme: "", readingMode: "auto", tocMode: "auto", readingFont: "auto", readingFonts: [], recent: [] };
  var _statusRightBase = "";
  var _statusTimer = 0;

  MDV.setStatus = function (p) {
    if (!p) return;
    if (p.left != null && statusLeftEl) statusLeftEl.textContent = p.left;
    if (p.mid != null && statusMidEl) statusMidEl.textContent = p.mid;
    if (p.right != null) {
      _statusRightBase = p.right;
      // 临时消息期间（setStatusTemp 生效中）不覆盖基础信息
      if (statusRightEl && !_statusTimer) statusRightEl.textContent = p.right;
    }
  };
  MDV.setStatusTemp = function (msg, ms) {
    if (!statusRightEl) return;
    statusRightEl.textContent = msg || "";
    if (_statusTimer) clearTimeout(_statusTimer);
    _statusTimer = setTimeout(function () {
      statusRightEl.textContent = _statusRightBase;
    }, ms || 2000);
  };

  function menuEl(tag, cls, text) {
    var e = document.createElement(tag);
    if (cls) e.className = cls;
    if (text != null) e.textContent = text;
    return e;
  }
  function closeMenus() {
    Array.prototype.forEach.call(document.querySelectorAll(".menu.open"),
      function (m) { m.classList.remove("open"); });
    Array.prototype.forEach.call(document.querySelectorAll(".menu-sub.open"),
      function (s) { s.classList.remove("open"); });
  }
  function closeMenuThen(fn) {
    return function (e) {
      e.stopPropagation();
      closeMenus();
      fn();
      renderMenus();
    };
  }
  function menuAction(it) {
    if (!it || it.disabled || it.info || it.group) return;
    if (it.ev) pushEvent(it.ev);
    else if (it.cmd) MDV.runCmd(it.cmd);
    else if (it.toggleToc) MDV.toggleToc();
    else if (it.palette) openPalette();
    else if (it.shortcuts) openHelp();
    else if (it.radio === "reading") { uiMeta.readingMode = it.value; pushEvent({ type: "readingMode", id: state.activeId, mode: it.value }); }
    else if (it.radio === "tocmode") { uiMeta.tocMode = it.value; pushEvent({ type: "tocMode", mode: it.value }); }
    else if (it.check === "toc") { MDV.toggleToc(); }
    else if (it.theme) { uiMeta.theme = it.theme; pushEvent({ type: "theme", id: it.theme }); }
    else if (it.radio === "font") { uiMeta.readingFont = it.value; pushEvent({ type: "readingFont", id: it.value }); }
  }
  function menuChecked(it) { return !!it.checked; }
  function buildMenuModel() {
    var themes = (uiMeta.themes || []).map(function (t) {
      return { label: t.name, theme: t.id, checked: t.id === uiMeta.theme };
    });
    var fonts = (uiMeta.readingFonts || []).map(function (f) {
      return { label: f.name, radio: "font", value: f.id, checked: f.id === uiMeta.readingFont };
    });
    var recents = (Array.isArray(uiMeta.recent) ? uiMeta.recent : []).slice(0, 10);
    var recentItems = recents.map(function (p) {
      return { label: basename(p), title: String(p),
               ev: { type: "openRecent", path: String(p) } };
    });
    var hasDocs = state.docs.size > 0;
    var seenLabel = MDV.tocStateLabel ? MDV.tocStateLabel() : "（自动）";
    var recentSection = recentItems.length
      ? recentItems.concat([{ sep: true },
          { label: "清除最近文件列表", ev: { type: "clearRecent" } }])
      : [{ label: "暂无最近文件", disabled: true }];
    return [
      { label: "文件", items: [
        { label: "打开…", acc: "Ctrl+O", ev: { type: "open" } },
        { label: "新建", acc: "Ctrl+N", ev: { type: "new" } },
        { sep: true },
        { label: "保存", acc: "Ctrl+S", ev: { type: "save" } },
        { label: "另存为…", acc: "Ctrl+Shift+S", ev: { type: "saveAs" } },
        { label: "导出 HTML…", ev: { type: "exportHtml" }, acc: "Ctrl+Shift+P" },
        { sep: true },
        { label: "最近文件", submenu: recentSection },
        { label: "关闭文件", acc: "Ctrl+W", ev: { type: "closeActive" }, disabled: !hasDocs },
        { sep: true },
        { label: "退出", acc: "Ctrl+Q", ev: { type: "quit" } }
      ]},
      { label: "编辑", items: [
        { label: "撤销", acc: "Ctrl+Z", cmd: "undo" },
        { label: "重做", acc: "Ctrl+Y", cmd: "redo" },
        { sep: true },
        { label: "剪切", acc: "Ctrl+X", cmd: "cut" },
        { label: "复制", acc: "Ctrl+C", cmd: "copy" },
        { label: "粘贴", acc: "Ctrl+V", cmd: "paste" },
        { label: "全选", acc: "Ctrl+A", cmd: "selectAll" },
        { sep: true },
        { label: "查找 / 替换…", acc: "Ctrl+F / Ctrl+H", cmd: "find" },
        { label: "复制纯文本", ev: { type: "copyPlain" } }
      ]},
      { label: "视图", items: [
        { label: "编辑 ⇄ 阅读", acc: "F2", cmd: "toggleMode" },
        { sep: true },
        { label: "排版模式", submenu: [
            { group: "阅读呈现" },
            { label: "自动", radio: "reading", value: "auto", checked: uiMeta.readingMode === "auto" },
            { label: "记录", radio: "reading", value: "note", checked: uiMeta.readingMode === "note" },
            { label: "书卷", radio: "reading", value: "book", checked: uiMeta.readingMode === "book" },
            { label: "文章", radio: "reading", value: "article", checked: uiMeta.readingMode === "article" },
            { label: "项目文档", radio: "reading", value: "doc", checked: uiMeta.readingMode === "doc" }
        ]},
        { label: "目录", submenu: [
            { label: "切换目录", acc: "Ctrl+Shift+O", toggleToc: true },
            { sep: true },
            { group: "目录规则" },
            { label: "自动（书卷显示 / 文档长文显示）", radio: "tocmode", value: "auto", checked: MDV.tocRule() === "auto" },
            { label: "始终显示", radio: "tocmode", value: "always", checked: MDV.tocRule() === "always" },
            { label: "始终隐藏", radio: "tocmode", value: "never", checked: MDV.tocRule() === "never" },
            { sep: true },
            { info: "当前：" + seenLabel }
        ]},
        { label: "外观", submenu: [
            { group: "主题" }
        ].concat(themes).concat([
            { sep: true },
            { group: "阅读字体" }
        ]).concat(fonts) }
      ]},
      { label: "帮助", items: [
        { label: "命令面板…", acc: "Ctrl+K", palette: true },
        { label: "快捷键面板…", shortcuts: true },
        { label: "关于", ev: { type: "about" } }
      ]}
    ];
  }
  function renderMenuRow(it) {
    if (it.sep) return menuEl("div", "menu-sep");
    if (it.group) return menuEl("div", "menu-item info", it.group);
    if (it.info) return menuEl("div", "menu-item info", it.info);
    var row = menuEl("button", "menu-item" + (menuChecked(it) ? " checked" : "") + (it.disabled ? " disabled" : ""));
    row.type = "button";
    if (it.disabled) row.disabled = true;
    if (it.title) row.title = it.title;
    row.appendChild(menuEl("span", "mi-label", (menuChecked(it) ? "✓ " : "") + it.label));
    if (it.acc) row.appendChild(menuEl("span", "mi-acc", it.acc));
    row.addEventListener("click", closeMenuThen(function () { menuAction(it); }));
    return row;
  }

  function renderMenuTree(items, container) {
    items.forEach(function (it) {
      if (it.submenu) {
        var wrap = menuEl("div", "has-sub");
        var btn = menuEl("button", "menu-item has-sub-btn");
        btn.type = "button";
        btn.style.width = "100%";
        btn.appendChild(menuEl("span", "mi-label", it.label));
        btn.appendChild(menuEl("span", "mi-sub", "▸"));
        var sub = menuEl("div", "menu-sub");
        sub.setAttribute("role", "menu");
        renderMenuTree(it.submenu, sub);
        btn.setAttribute("aria-haspopup", "menu");
        btn.setAttribute("aria-expanded", "false");
        btn.addEventListener("click", function (e) {
          e.stopPropagation();
          var open = !sub.classList.contains("open");
          Array.prototype.forEach.call(container.querySelectorAll(".menu-sub.open"),
            function (s) { s.classList.remove("open"); });
          if (open) sub.classList.add("open");
          btn.setAttribute("aria-expanded", open ? "true" : "false");
        });
        btn.addEventListener("keydown", function (e) {
          if (e.key === "ArrowRight" || e.key === "Enter" || e.key === " ") {
            e.preventDefault(); e.stopPropagation();
            Array.prototype.forEach.call(container.querySelectorAll(".menu-sub.open"),
              function (s) { s.classList.remove("open"); });
            sub.classList.add("open");
            btn.setAttribute("aria-expanded", "true");
            var first = sub.querySelector("button.menu-item:not(.disabled)");
            if (first) first.focus();
          } else if (e.key === "Escape") {
            e.preventDefault();
            sub.classList.remove("open");
            btn.focus();
          }
        });
        wrap.appendChild(btn);
        wrap.appendChild(sub);
        container.appendChild(wrap);
        return;
      }
      container.appendChild(renderMenuRow(it));
    });
  }

  function focusMenuItem(container, delta) {
    var items = Array.prototype.slice.call(
      container.querySelectorAll("button.menu-item:not(.disabled)"));
    if (!items.length) return;
    var i = items.indexOf(document.activeElement);
    if (i < 0) i = delta > 0 ? -1 : 0;
    i = (i + delta + items.length) % items.length;
    items[i].focus();
  }
  function focusMenuEdge(container, edge) {
    var items = Array.prototype.slice.call(
      container.querySelectorAll("button.menu-item:not(.disabled)"));
    var target = edge === "home" ? items[0] : items[items.length - 1];
    if (target) target.focus();
  }

  function renderMenus() {
    if (!menubarEl) return;
    menubarEl.innerHTML = "";
    if (uiMeta.chrome === "native") return;
    buildMenuModel().forEach(function (m) {
      var wrap = menuEl("div", "menu");
      var btn = menuEl("button", "menu-btn", m.label);
      btn.setAttribute("aria-haspopup", "menu");
      btn.setAttribute("aria-expanded", "false");
      var pop = menuEl("div", "menu-pop");
      pop.setAttribute("role", "menu");
      btn.addEventListener("click", function (e) {
        e.stopPropagation();
        var wasOpen = wrap.classList.contains("open");
        closeMenus();
        btn.setAttribute("aria-expanded", wasOpen ? "false" : "true");
        if (!wasOpen) {
          wrap.classList.add("open");
          var first = pop.querySelector("button.menu-item:not(.disabled)");
          if (first) first.focus();
        }
      });
      btn.addEventListener("keydown", function (e) {
        if (e.key === "ArrowDown" || e.key === "ArrowUp") {
          e.preventDefault();
          if (!wrap.classList.contains("open")) btn.click();
          focusMenuItem(pop, e.key === "ArrowDown" ? 1 : -1);
        } else if (e.key === "Escape" && wrap.classList.contains("open")) {
          e.preventDefault(); closeMenus(); btn.focus();
        }
      });
      renderMenuTree(m.items, pop);
      wrap.appendChild(btn);
      wrap.appendChild(pop);
      menubarEl.appendChild(wrap);
    });
  }
  document.addEventListener("keydown", function (e) {
    var openMenu = document.querySelector(".menu.open .menu-pop");
    if (!openMenu) return;
    var host = openMenu;
    var inSub = document.activeElement && document.activeElement.closest(".menu-sub.open");
    if (inSub) host = inSub;
    if (e.key === "ArrowDown") { e.preventDefault(); focusMenuItem(host, 1); }
    else if (e.key === "ArrowUp") { e.preventDefault(); focusMenuItem(host, -1); }
    else if (e.key === "Home") { e.preventDefault(); focusMenuEdge(host, "home"); }
    else if (e.key === "End") { e.preventDefault(); focusMenuEdge(host, "end"); }
    else if (e.key === "Escape") { e.preventDefault(); closeMenus(); }
    else if (e.key === "ArrowLeft" && inSub) {
      e.preventDefault();
      inSub.classList.remove("open");
      var parentBtn = inSub.parentElement.querySelector("button.has-sub-btn");
      if (parentBtn) parentBtn.focus();
    }
  });
  document.addEventListener("click", function () { closeMenus(); });

  MDV.setUIMeta = function (meta) {
    if (meta) {
      var reflow = ["readingFontCss", "readingSize", "readingLeading", "readingGap", "splitNotes"].some(
        key => key in meta && meta[key] !== uiMeta[key]);
      for (var k in meta) uiMeta[k] = meta[k];
      var rootStyle = document.documentElement.style;
      // 外壳色板由 Python theme.py shell_vars() 下发（specs/60-视觉与排版/01-主题与颜色.md 「系统主题跟随与外壳 token」）
      if (meta.shellVars) {
        for (var sk in meta.shellVars) rootStyle.setProperty(sk, meta.shellVars[sk]);
      }
      if (meta.docMaxWidth) rootStyle.setProperty("--doc-max-width", Math.round(meta.docMaxWidth) + "px");
      if (reflow) MDV.reflow(readerEl, function () {
        if (uiMeta.readingFontCss) rootStyle.setProperty("--reading-font", uiMeta.readingFontCss);
        else rootStyle.removeProperty("--reading-font");
        readerEl.style.setProperty("--size-step", (uiMeta.readingSize || 0) * 2 + "px");
        readerEl.style.setProperty("--leading-step", (uiMeta.readingLeading || 0) * .15);
        readerEl.style.setProperty("--gap-step", (uiMeta.readingGap || 0) * .2 + "em");
        readerEl.classList.toggle("split-notes", !!uiMeta.splitNotes);
        if (state.activeId != null && state.mode === "reader") MDV.refreshToc(readerEl.dataset.layout);
      });
    }
    document.body.classList.toggle("chrome-native", uiMeta.chrome === "native");
    document.body.classList.toggle("shell-dark", !!uiMeta.shellDark);
    renderMenus();
    renderStartRecent();
    updateModeChip();
  };

  // ---- 命令面板 Ctrl+K（第三期，2026-11-06 增补：快捷键列 + 勾选态 + 子序列匹配）----
  var paletteEl = document.getElementById("palette");
  var paletteInput = document.getElementById("palette-input");
  var paletteList = document.getElementById("palette-list");
  var _palSel = -1, _palItems = [], _palReturnFocus = null;

  function flattenMenuItems(items, prefix) {
    var out = [];
    (items || []).forEach(function (it) {
      if (it.sep || it.group || it.info || it.disabled) return;
      if (it.submenu) {
        out = out.concat(flattenMenuItems(it.submenu, prefix + " › " + it.label));
        return;
      }
      var kbd = it.acc || "";
      out.push({ label: prefix + " › " + it.label, kbd: kbd, it: it });
    });
    return out;
  }
  function collectCommands() {
    var out = [];
    buildMenuModel().forEach(function (m) {
      out = out.concat(flattenMenuItems(m.items, m.label));
    });
    return out;
  }
  function normQ(s) { return String(s || "").toLowerCase().replace(/\s+/g, ""); }
  function subsequence(q, s) {
    var i = 0;
    for (var j = 0; j < s.length && i < q.length; j++) if (s.charAt(j) === q.charAt(i)) i++;
    return i === q.length;
  }
  function matchCommand(c, q) {
    if (!q) return true;
    var hay = normQ(c.label + " " + c.kbd);
    if (hay.indexOf(q) >= 0) return true;
    return subsequence(q, hay);
  }
  function selectCommand(index, reveal) {
    if (!_palItems.length) return;
    var next = (index + _palItems.length) % _palItems.length;
    if (next === _palSel) return;
    var oldRow = paletteList.children[_palSel];
    if (oldRow) {
      oldRow.classList.remove("sel");
      oldRow.setAttribute("aria-selected", "false");
    }
    _palSel = next;
    var row = paletteList.children[next];
    row.classList.add("sel");
    row.setAttribute("aria-selected", "true");
    paletteInput.setAttribute("aria-activedescendant", row.id);
    if (reveal) row.scrollIntoView({ block: "nearest" });
  }

  function renderPalette(q) {
    q = normQ(q);
    _palItems = collectCommands().filter(function (c) { return matchCommand(c, q); });
    _palSel = -1;
    paletteInput.removeAttribute("aria-activedescendant");
    var rows = document.createDocumentFragment();
    if (!_palItems.length) {
      rows.appendChild(menuEl("div", "pal-empty", "无匹配命令"));
    }
    _palItems.forEach(function (c, i) {
      var row = menuEl("button", "pal-item");
      row.type = "button";
      row.id = "pal-option-" + i;
      row.tabIndex = -1;
      row.setAttribute("role", "option");
      row.setAttribute("aria-selected", "false");
      var check = menuEl("span", "pal-check", menuChecked(c.it) ? "✓" : "");
      check.setAttribute("aria-hidden", "true");
      row.appendChild(check);
      row.appendChild(menuEl("span", "pal-label", c.label));
      if (c.kbd) row.appendChild(menuEl("span", "pal-kbd", c.kbd));
      row.addEventListener("pointermove", function (e) {
        if (e.pointerType !== "touch") selectCommand(i, false);
      });
      row.addEventListener("mousedown", function (e) { e.preventDefault(); });
      row.addEventListener("click", function () { selectCommand(i, false); runPalette(); });
      rows.appendChild(row);
    });
    paletteList.replaceChildren(rows);
    paletteList.scrollTop = 0;
    selectCommand(0, false);
  }
  function runPalette() {
    var c = _palItems[_palSel];
    if (!c) return;
    closePalette();
    menuAction(c.it);
  }
  function openPalette() {
    if (!paletteEl) return;
    if (paletteEl.hidden) _palReturnFocus = document.activeElement;
    paletteEl.inert = false;
    paletteEl.hidden = false;
    paletteInput.value = "";
    paletteInput.setAttribute("aria-expanded", "true");
    renderPalette("");
    paletteInput.focus({ preventScroll: true });
  }
  function closePalette() {
    if (!paletteEl || paletteEl.hidden) return;
    paletteInput.setAttribute("aria-expanded", "false");
    paletteInput.removeAttribute("aria-activedescendant");
    paletteEl.inert = true;
    paletteEl.hidden = true;
    if (_palReturnFocus && _palReturnFocus.isConnected) _palReturnFocus.focus({ preventScroll: true });
    _palReturnFocus = null;
  }
  if (paletteEl) {
    paletteEl.addEventListener("mousedown", function (e) { if (e.target === paletteEl) closePalette(); });
  }
  if (paletteInput) {
    paletteInput.addEventListener("input", function () { renderPalette(paletteInput.value); });
    paletteInput.addEventListener("keydown", function (e) {
      e.stopPropagation();
      if (e.isComposing) return;
      if (e.key === "Escape") { e.preventDefault(); closePalette(); }
      else if (e.key === "ArrowDown") { e.preventDefault(); selectCommand(_palSel + 1, true); }
      else if (e.key === "ArrowUp") { e.preventDefault(); selectCommand(_palSel - 1, true); }
      else if (e.key === "Tab") closePalette();
      else if (e.key === "Enter") { e.preventDefault(); runPalette(); }
    });
  }
  MDV.openPalette = openPalette;
  MDV.closePalette = closePalette;

  // ---- 帮助面板（MDV_SHORTCUTS 单一来源，specs/60-视觉与排版/00-视觉总则.md）----
  var _shortcutGroups = null;
  function groupShortcuts() {
    if (_shortcutGroups) return _shortcutGroups;
    var order = ["全局", "阅读态", "编辑器内"];
    var groups = {};
    SHORTCUTS.forEach(function (s) {
      var scope = s.scope || "全局";
      (groups[scope] = groups[scope] || []).push(s);
    });
    _shortcutGroups = order.filter(function (k) { return groups[k]; })
      .concat(Object.keys(groups).filter(function (k) { return order.indexOf(k) < 0; }))
      .map(function (k) { return { name: k, items: groups[k] }; });
    return _shortcutGroups;
  }
  function renderHelp() {
    if (!helpListEl) return;
    helpListEl.innerHTML = "";
    groupShortcuts().forEach(function (g) {
      var h = document.createElement("div");
      h.className = "help-group-title";
      h.textContent = g.name;
      helpListEl.appendChild(h);
      g.items.forEach(function (s) {
        var row = document.createElement("div");
        row.className = "help-row";
        var kbd = document.createElement("span");
        kbd.className = "help-keys";
        kbd.textContent = s.keys;
        var desc = document.createElement("span");
        desc.className = "help-desc";
        desc.textContent = s.desc;
        row.appendChild(kbd); row.appendChild(desc);
        helpListEl.appendChild(row);
      });
    });
  }
  function openHelp() {
    if (!helpEl) return;
    renderHelp();
    helpEl.hidden = false;
    if (helpCloseBtn) helpCloseBtn.focus();
  }
  function closeHelp() {
    if (helpEl) helpEl.hidden = true;
  }
  MDV.openHelp = openHelp;
  MDV.closeHelp = closeHelp;
  if (helpCloseBtn) helpCloseBtn.addEventListener("click", closeHelp);
  if (helpEl) helpEl.addEventListener("mousedown", function (e) { if (e.target === helpEl) closeHelp(); });
  document.addEventListener("keydown", function (e) {
    if (e.key === "Escape" && helpEl && !helpEl.hidden) closeHelp();
  });

  // ---- 开始页（零文档状态）----
  if (startEl) {
    Array.prototype.forEach.call(startEl.querySelectorAll(".start-btn"), function (btn) {
      btn.addEventListener("click", function () {
        var action = btn.getAttribute("data-action");
        if (action === "open") pushEvent({ type: "open" });
        else if (action === "new") pushEvent({ type: "new" });
      });
    });
    var startHelpBtn = document.getElementById("start-help");
    if (startHelpBtn) startHelpBtn.addEventListener("click", openHelp);
  }

  window.__appReady = true;
})();
