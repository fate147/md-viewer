// 阅读偏好只改变显示。结构判别与 F2 的技术文档保护相互独立。
(function (MDV) {
  "use strict";
  const stamp = /^\s*(?:[\[【(（]?(?:(?:\d{4}[-/.年])?\d{1,2}[-/.月]\d{1,2}日?\s*)?\d{1,2}[:：]\d{2}(?:[:：]\d{2})?[\]】)）]?\s*)/;
  const speaker = /^\s*(?:发言人|说话人|讲话人|讲者|Speaker|主持人|采访者|受访者|提问者|[\u3400-\u9fffA-Za-z]{1,5})[ \t]*[A-Za-z0-9一二三四五六七八九十]{0,3}[：:](?!\/\/)\s*/i;
  const metadata = /^(?:作者|撰文|文[ /／]|来源|发布(?:于|时间)|更新于|译者|日期|时间[：:]|\d{4}[-/.年]\d{1,2}[-/.月]\d{1,2})/;
  const dialogue = /^[“「『"]/;
  const oral = /我觉得|我想(?:说|了)|我跟你说|其实我|说实话|这个事情|这个东西|怎么说呢|就是说|的话[，。]|然后呢|然后我|嗯[，。]|呃[，。]|对吧|你知道(?:吗|吧)|今天我/;
  const scene = /^(?:[*＊·•—━～~\-]\s*){3,}$/;

  function prefix(s) {
    const time = stamp.exec(s);
    const tail = time ? s.slice(time[0].length) : s;
    const who = /^(?:作者|日期|摘要|导语|来源|https?)[:：]/i.test(tail) ? null : speaker.exec(tail);
    return (time ? time[0].length : 0) + (who ? who[0].length : 0);
  }

  MDV.detectLayout = function (source, kind, name) {
    // 限制扫描范围。样本边界跳过不完整行，代码围栏里的文字不参加正文分类。
    const md = kind === "markdown";
    const n = source.length;
    const samples = n <= 73728 ? [source] : [
      source.slice(0, 49152), source.slice((n >> 1) - 6144, (n >> 1) + 6144), source.slice(-12288)
    ];
    let chapters = 0, volume = false, quoted = 0, spoken = 0, times = 0, voices = 0;
    let headings = 0, lists = 0, inline = 0, links = 0, tables = 0, fences = 0;
    let lines = 0, short = 0, han = 0, byline = false, technical = 0;
    samples.forEach((sample, index) => {
      const rows = sample.split("\n");
      let fence = "";
      for (let i = index ? 1 : 0; i < rows.length - (index < samples.length - 1 ? 1 : 0); i++) {
        let t = rows[i].trim();
        if (!t) continue;
        if (md) {
          if (/^(?:`{3,}|~{3,})/.test(t)) {
            if (!fence) { fence = t[0]; fences++; }
            else if (t[0] === fence) fence = "";
            continue;
          }
          if (fence) continue;
          if (/^#{1,6}\s/.test(t)) { headings++; t = t.replace(/^#+\s+/, ""); }
          if (/^\|?\s*:?-{2,}:?\s*\|\s*:?-{2,}:?(?:\s*\|\s*:?-{2,}:?)*\s*\|?$/.test(t)) tables++;
          if (/`[^`\n]+`/.test(t)) inline++;
          if (/\]\([^)]+\)/.test(t)) links++;
        }
        if (/^(?:[-*+]|\d+[.)、])\s+/.test(t)) lists++;
        if (/(?:接口|部署|依赖|构建|安装步骤|运行环境|命令行|配置项|环境变量|验收标准|\b(?:npm|API|git|HTTP|SDK|CLI|JSON)\b)/i.test(t)) technical++;
        const structure = MDV.structKindOf(t);
        if (structure) { chapters++; if (structure === "volume") volume = true; continue; }
        if (metadata.test(t) && t.length <= 80 && !stamp.test(t)) byline = true;
        if (dialogue.test(t)) quoted++;
        if (stamp.test(t)) times++;
        else if (prefix(t)) voices++;
        if (oral.test(t)) spoken++;
        if (/[\u3400-\u9fff]/.test(t)) han++;
        if (t.length <= 34) short++;
        lines++;
      }
    });
    const projectName = /^(?:readme|changelog|agents|contributing|license|spec|todo|开发计划|项目说明|接口文档)(?:[._-]|$)/i.test(name);
    const traits = [lists >= 3, inline >= 2, links >= 3, tables > 0, fences > 0, technical >= 2].filter(Boolean).length;
    if (volume || chapters >= 2 || (chapters && quoted)) return "book";
    if (projectName || (traits >= 2 && (headings >= 2 || technical >= 2 || traits >= 3)) ||
        (headings >= 2 && (fences + tables >= 2 || lists >= 5 || inline >= 4)) ||
        (technical >= 3 && lists >= 2)) return "doc";
    if (times >= 2 || (times && (voices || spoken)) || (!byline && (voices >= 2 || spoken >= 2))) return "note";
    if (chapters || (quoted >= 3 && quoted * 4 >= lines)) return "book";
    if (!headings && !byline && (spoken || times || (han && short >= lines * .7 && lines <= 80))) return "note";
    return "article";
  };

  MDV.possibleTitle = function (t) {
    return t.length <= 30 && !MDV.structKindOf(t) && !metadata.test(t) && !prefix(t) &&
      !/^[#`>*_\-~\[]|[。！？；，：]$/.test(t);
  };

  function markLine(el, raw) {
    const text = raw.trim();
    if (/^[\t \u3000]/.test(raw)) el.classList.add("indented");
    if (dialogue.test(text)) el.classList.add("dialogue");
    if (text.length < 90 && metadata.test(text)) el.classList.add("byline");
    if (/^(摘要|导语|提要)[：:]/.test(text)) el.classList.add("abstract");
    if (/^(?:图注[：:]|图\s*\d+[：:.\s])/.test(text)) el.classList.add("caption");
    if (text.length < 40 && scene.test(text)) el.classList.add("scene");
  }

  // 原文逐字放进文本节点，长段只在句末划分可切换的显示片段。
  function appendText(el, raw) {
    let start = prefix(raw);
    if (start) {
      const span = document.createElement("span");
      span.className = "record-meta";
      span.textContent = raw.slice(0, start);
      el.append(span);
    }
    if (raw.length > 220) {
      const stops = /[。！？!?][”」』"]?/g;
      let m;
      while ((m = stops.exec(raw)) && raw.length - stops.lastIndex > 36) {
        if (stops.lastIndex - start < 108) continue;
        const part = document.createElement("span");
        part.className = "record-part";
        part.textContent = raw.slice(start, stops.lastIndex);
        el.append(part);
        start = stops.lastIndex;
      }
    }
    if (start < raw.length) el.append(raw.slice(start));
  }

  MDV.fillPlainBlock = function (pre, block, headingId) {
    const lines = block.raw.match(/[^\n]*\n|[^\n]+$/g) || [];
    let afterHeading = block.afterHeading;
    let blank = block.afterBlank;
    for (let i = 0; i < lines.length; i++) {
      const raw = lines[i], t = raw.trim();
      if (!t) {
        const spacer = document.createElement("span");
        spacer.className = "text-blank";
        spacer.textContent = raw;
        pre.append(spacer);
        blank = true;
        continue;
      }
      const line = document.createElement("span");
      line.className = "text-line";
      const continued = !i && block.continued;
      const kind = !continued && MDV.structKindOf(t);
      if (kind || (block.title && i === block.titleLine)) {
        line.dataset.kind = kind || "title";
        line.setAttribute("role", "heading");
        line.setAttribute("aria-level", kind === "chapter" ? "3" : kind ? "2" : "1");
        if (kind) line.id = headingId(t);
        line.textContent = raw;
        afterHeading = true;
      } else {
        if (afterHeading || continued) line.classList.add("flush");
        if (blank || continued || afterHeading) line.classList.add("no-gap");
        markLine(line, raw);
        appendText(line, raw);
        afterHeading = false;
      }
      pre.append(line);
      blank = false;
    }
  };

  MDV.decorateProse = function (root) {
    for (const p of root.querySelectorAll(":scope > p")) {
      if (p.querySelector("img") && !p.textContent.trim()) { p.classList.add("illustration"); continue; }
      markLine(p, p.textContent);
      // 保留链接、行内代码、强调等已有 DOM，只装饰每行开头的直接文本。
      for (const text of Array.from(p.childNodes)) {
        if (text.nodeType !== 3 || (text.previousSibling && text.previousSibling.nodeName !== "BR")) continue;
        const value = text.nodeValue;
        const newDialogue = text.previousSibling && dialogue.test(value.replace(/^\r?\n/, ""));
        if (!newDialogue && !prefix(value) && value.length <= 220) continue;
        const frag = newDialogue ? document.createElement("span") : document.createDocumentFragment();
        if (newDialogue) frag.className = "dialogue-start";
        appendText(frag, value);
        text.replaceWith(frag);
      }
    }
  };

  // 连续预览多个版式时复用最初的字位，避免每次重新取字累积偏移。
  // 锚点与挂载的 DOM 同寿命。用户滚动、切标签或重建段落后重新取字。
  const positions = new WeakMap();
  let changeId = 0;
  MDV.reflow = function (reader, change) {
    const id = ++changeId;
    const owner = MDV.readerDocument();
    if (!owner || !reader.clientHeight) { change(); return; }
    const top = reader.scrollTop;
    const rendered = reader.firstElementChild;
    const saved = rendered && positions.get(rendered);
    const reuse = saved && Math.abs(saved.top - top) <= 1 && reader.contains(saved.range.startContainer);
    const box = reader.getBoundingClientRect();
    const ratio = top / Math.max(1, reader.scrollHeight - reader.clientHeight);
    const range = reuse ? saved.range : top > 1 && document.caretRangeFromPoint &&
      document.caretRangeFromPoint(box.left + box.width * .43, box.top + 65);
    const anchor = range && reader.contains(range.startContainer) && range.startContainer.nodeType === 3 ? range : null;
    const y = reuse ? saved.y : anchor && anchor.getBoundingClientRect().top;
    function restore() {
      if (id !== changeId || owner !== MDV.readerDocument() || rendered !== reader.firstElementChild || !reader.clientHeight) return;
      MDV.measureTypography();
      if (anchor && rendered && anchor.startContainer.isConnected) {
        reader.scrollTop += anchor.getBoundingClientRect().top - y;
        positions.set(rendered, { range: anchor, y, top: reader.scrollTop });
      } else {
        reader.scrollTop = ratio * (reader.scrollHeight - reader.clientHeight);
      }
    }
    change();
    restore();
    const restored = reader.scrollTop;
    if (document.fonts.status === "loading") document.fonts.ready.then(() => {
      if (Math.abs(reader.scrollTop - restored) <= 2) restore();
    });
  };
})(window.MDV);
