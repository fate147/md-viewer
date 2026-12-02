#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""MD Viewer 入口：WebView2 单页双态架构（2026-10-11 重构）。

编辑器（CodeMirror 6）与阅读层同页共存于 assets/app.html，F2 页内显隐
切换；Tk 只剩窗口壳（菜单/状态栏/文件对话框/配置）。文本缓冲的权威在
页面，Python 只存元数据；落盘经桥异步拉全文。

铁律（2026-10-01/11 实测）：
- WebView2 是 STA COM 组件：必须在 import tkinter/clr 之前对主线程
  CoInitializeEx(STA)；Tk mainloop 留在主线程，绝不挪进 CLR 托管线程。
- .NET 事件回调里只允许 queue.put（ui/web_client.py 已收敛）；
  App 侧一切事件都来自主线程常驻轮询器的分发。
"""

from __future__ import annotations

import re
import sys
import webbrowser
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import tkinter as tk

from core.session import tab_key
from ui.web_client import (EXIT_NO_WEBVIEW2, EXIT_RUNTIME_BROKEN, WebClient,
                           assets_dir, webview_available)


def _trace(msg: str) -> None:
    """启动追踪：设 MDV_BOOT_TRACE=1 时打到 stderr（windowed exe 默认无输出，
    控制台调试版配合使用；2026-10-11 排查打包假活加的）。"""
    import os
    if os.environ.get("MDV_BOOT_TRACE"):
        print(f"[boot] {msg}", file=sys.stderr, flush=True)


class App:
    """应用控制器：状态中心 + 事件路由（桥事件 → actions）。"""

    def __init__(self, root: tk.Tk) -> None:
        self.root = root
        self._loaded: set[int] = set()   # JS 侧已持有内容的 tab id
        self._save_timer = None
        self._web_ready = False
        # TTS 控制器（specs/40-功能域/03-TTS语音播报.md）：实例化轻量、不 import edge_tts（懒加载在 play 时）。
        from services.tts import TTSController
        self.tts = TTSController()
        self._tts_poll_after = None

        # 尺寸与配置必须紧跟建窗（specs/10-架构/02-启动时序.md 「窗口外壳与自绘标题栏」 ⑤）：任何可能早到的绘制
        # 都只能发生在最终尺寸上，禁止再排在 title/icon/minsize 之后。
        from core import config as config_mod
        from core import theme as theme_mod
        from core.session import Session

        self.config = config_mod.load()
        self.theme_id = self.config.get("theme", "paper")
        self.sess = Session()
        geo, self._normal_geo = self._resolve_startup_geometry(
            self.config.get("window", {}))
        self.root.geometry(geo)
        try:
            # 万一在此之前已有一帧被绘制，也应是主题底色而不是系统灰
            self.root.configure(bg=theme_mod.get(self.theme_id)["ui"]["bg"])
        except Exception:
            pass

        self.root.title("MD Viewer")
        self._set_window_icon()
        self.root.minsize(600, 400)
        self.root.protocol("WM_DELETE_WINDOW", self._quit)
        # 隐藏建窗：全部初始化完再 deiconify（深色主题下避免先露一帧白）
        self.root.withdraw()

        # 首帧主题：宿主底色 + 控件 DefaultBackgroundColor + 页面 hash 注入
        self.web = WebClient(root, on_ready=self._on_web_ready,
                             on_event=self._on_web_event, on_nav=self._on_nav,
                             bg=theme_mod.get(self.theme_id)["ui"]["bg"],
                             theme_vars=theme_mod.css_vars(self.theme_id),
                             width=self._normal_geo["width"],
                             height=self._normal_geo["height"])
        from ui.main_window import MainWindow
        self.win = MainWindow(root, self, self.web)

        self.win.apply_theme(self.theme_id)
        self.win.refresh_recent_menu(self.config.get("recent_files", []))

        # 第二期：自定义外壳（去系统标题栏 + 自绘标题栏，specs/10-架构/02-启动时序.md 「窗口外壳与自绘标题栏」）
        # 映射前先试一刀（省闪白），真正生效在映射后——Tk 映射时可能新建顶层句柄。
        self._cfg_after = None
        if self.config.get("window", {}).get("chrome", "custom") == "custom":
            self.root.bind("<Configure>", self._on_configure, add=True)
            self.root.bind("<Map>", self._apply_custom_frame, add=True)
            self._apply_custom_frame()
            self.root.after(180, self._apply_custom_frame)

        # 窗口等页面绘制完成再显示（_on_web_ready → _reveal）：WebView2 初始化
        # 完成前控件是白底，此时露窗必然闪一帧白。3s 兜底防页面异常时永不显示。
        self._revealed = False
        self.root.after(3000, self._reveal)

    def _resolve_startup_geometry(self, w: dict) -> tuple[str, dict]:
        """启动尺寸（specs/10-架构/02-启动时序.md 「窗口外壳与自绘标题栏」）：始终普通窗口，夹到屏幕 90% 内并居中。

        旧配置若接近全屏（多为历史最大化时误存），回落默认 1200×800。
        """
        sw = max(1, int(self.root.winfo_screenwidth()))
        sh = max(1, int(self.root.winfo_screenheight()))
        dw, dh = 1200, 800
        try:
            width = int(w.get("width") or dw)
            height = int(w.get("height") or dh)
        except (TypeError, ValueError):
            width, height = dw, dh
        try:
            nearly_full = (width * height >= sw * sh * 0.85 or
                           (width >= sw - 20 and height >= sh - 20))
        except Exception:
            nearly_full = False
        if nearly_full:
            width, height = dw, dh
        max_w = max(600, int(sw * 0.9))
        max_h = max(400, int(sh * 0.9))
        width = min(max(width, 600), max_w)
        height = min(max(height, 400), max_h)
        try:
            x = int(w["x"]) if w.get("x") is not None else (sw - width) // 2
            y = int(w["y"]) if w.get("y") is not None else (sh - height) // 2
        except (KeyError, TypeError, ValueError):
            x, y = (sw - width) // 2, (sh - height) // 2
        x = min(max(x, 0), max(0, sw - width))
        y = min(max(y, 0), max(0, sh - height))
        normal = {"width": width, "height": height, "x": x, "y": y}
        return f"{width}x{height}+{x}+{y}", normal

    def _apply_custom_frame(self, _event=None) -> None:
        """去标题栏 + 圆角 + WndProc。可重复调用：每次按当前句柄重套。

        关键：映射前那次 apply 作用在 Tk 的临时句柄上，窗口真正 map 后
        句柄可能换新；不允许一次性标记跳过 Map 后的重套（见 「窗口外壳与自绘标题栏」
        「Map 后重套」）。
        """
        try:
            from ui import win_chrome
            from core import theme as theme_mod
            bg = theme_mod.get(self.theme_id)["ui"]["bg"]
            hwnd = win_chrome.apply_custom(
                self.root,
                self.config.get("layout", {}).get("ui_theme", "system"),
                content_dark=(self.theme_id == "midnight"),
                bg_hex=bg)
            if hwnd:
                win_chrome.install_wndproc(self.root, hwnd)
        except Exception:
            pass

    def _on_configure(self, _event=None) -> None:
        """记录正常尺寸，并在尺寸变化后（去抖）重算 Win10 圆角。"""
        try:
            if self.root.state() == "normal":
                m = re.match(r"(\d+)x(\d+)([+-]\d+)([+-]\d+)",
                             self.root.geometry())
                if m:
                    width, height = int(m.group(1)), int(m.group(2))
                    if width >= 600 and height >= 400:
                        self._normal_geo = {
                            "width": width, "height": height,
                            "x": int(m.group(3)), "y": int(m.group(4)),
                        }
        except Exception:
            pass
        try:
            if self._cfg_after:
                self.root.after_cancel(self._cfg_after)
        except Exception:
            pass
        self._cfg_after = self.root.after(140, self._apply_round)

    def _apply_round(self) -> None:
        self._cfg_after = None
        try:
            from ui import win_chrome
            win_chrome.apply_round_region(self.root)
        except Exception:
            pass

    def _push_window_title(self, text: str) -> None:
        """同步窗口标题：Tk 标题 + 页面自绘标题栏。"""
        self.root.title(text)
        try:
            self.web.set_window_title(text)
        except Exception:
            pass

    def _win_min(self) -> None:
        try:
            from ui import win_chrome
            win_chrome.minimize(self.root)
        except Exception:
            pass

    def _win_max(self) -> None:
        try:
            from ui import win_chrome
            win_chrome.toggle_maximize(self.root)
        except Exception:
            pass

    def _win_drag(self) -> None:
        try:
            from ui import win_chrome
            win_chrome.drag(self.root)
        except Exception:
            pass

    def _win_resize(self, edge: str) -> None:
        """边缘/角落缩放：交系统原生 resize 循环（specs/10-架构/02-启动时序.md 「窗口外壳与自绘标题栏」）。

        旧实现是 Python 主线程轮询 GetCursorPos + SetWindowPos + root.update()，
        每帧都经过桥轮询与 Tk/WebView 重排，拖边框和拖角明显发涩；
        现改为 WM_NCLBUTTONDOWN + HT 码，由系统像拖原生边框一样处理。
        """
        try:
            from ui import win_chrome
            win_chrome.resize(self.root, edge or "")
        except Exception:
            pass

    def _set_window_icon(self) -> None:
        """标题栏/任务栏图标（缺文件不影响启动）。"""
        ico = assets_dir() / "mdviewer.ico"
        try:
            self.root.iconbitmap(str(ico))
        except tk.TclError:
            pass

    # ================================================================ 页面就绪 / 初始内容

    def _reveal(self) -> None:
        """显示主窗口（页面已绘制或超时兜底）。重复调用无副作用。"""
        if getattr(self, "_revealed", False):
            return
        self._revealed = True
        # 分开 try：alpha 恢复失败绝不能连带跳过 deiconify/lift（否则窗口永久透明）
        try:
            self.root.deiconify()
        except Exception:
            pass
        try:
            # 恢复不透明度（「窗口外壳与自绘标题栏」 ④ 的 alpha=0 兜底）；此刻窗口已是最终尺寸
            self.root.attributes("-alpha", 1.0)
        except Exception:
            pass
        try:
            self.root.lift()
            self.root.update_idletasks()
        except Exception:
            pass
        # 窗口真正 map 后句柄可能换新：在这里再兜一次（「窗口外壳与自绘标题栏」「Map 后重套」）
        try:
            self._apply_custom_frame()
        except Exception:
            pass

    def _on_web_ready(self) -> None:
        self._web_ready = True
        from core import theme as theme_mod
        f = self.config.get("font", {})
        self.web.set_theme(theme_mod.css_vars(self.theme_id))
        self.web.set_font(f.get("size", 17), f.get("family", "Georgia"))
        self.web.set_reading_mode(
            self.config.get("layout", {}).get("reading_mode", "auto"))
        # 启动只下发初始状态，不写 manual —— 否则文档模式的 auto 隐藏会失效
        self.web.set_toc_mode(
            self.config.get("layout", {}).get("toc_mode", "auto"))
        self.web.init_toc_visible(
            bool(self.config.get("layout", {}).get("toc_visible", True)))
        self._send_ui_meta()
        # 先显示、后灌内容（specs/10-架构/02-启动时序.md 「窗口外壳与自绘标题栏」 ⑥）：窗口先以最终尺寸上屏，
        # 大文档分块推送在已显示的窗口里填充，不再阻塞首屏。
        self._reveal()
        self._init_content()
        self._poll_tts()        # 启动 TTS 事件轮询（specs/40-功能域/03-TTS语音播报.md 「后台线程纪律」/05）

    # ================================================================ TTS 轮询（specs/40-功能域/03-TTS语音播报.md）

    def _poll_tts(self) -> None:
        """主线程轮询 TTS 事件 → 转换后下发页面播放条。仅读队列，零阻塞。"""
        try:
            for ev in self.tts.drain():
                t = ev.get("type")
                if t == "ttsChunk":
                    # 绝对路径 → 虚拟 host URL（mdv.cache → 缓存根，web_client 已映射）
                    import os
                    from urllib.parse import quote
                    from services.tts import cache_root
                    path = ev.get("path", "")
                    try:
                        rel = os.path.relpath(path, str(cache_root())).replace("\\", "/")
                        audio_url = "https://mdv.cache/" + quote(rel, safe="/")
                    except Exception:
                        audio_url = ""
                    self.web.set_tts_state({
                        "state": "chunk",
                        "index": ev.get("index", 0),
                        "url": audio_url,
                        "cached": bool(ev.get("cached")),
                    })
                elif t == "ttsProgress":
                    self.web.set_tts_state({
                        "state": "progress",
                        "index": ev.get("index", 0),
                        "total": ev.get("total", 0),
                        "percent": ev.get("percent", 0),
                    })
                elif t == "ttsState":
                    self.web.set_tts_state({"state": ev.get("state", "idle")})
                elif t == "ttsSkip":
                    # 空音频块跳过（specs/40-功能域/03-TTS语音播报.md 「失败与降级」）：状态栏轻提示，不影响播放条
                    self.win.statusbar.set_temp(
                        f"第 {ev.get('index', '?')} 段无音频，已跳过")
                elif t == "ttsError":
                    self.web.set_tts_state({
                        "state": "error",
                        "message": ev.get("message", ""),
                    })
                    if ev.get("fatal"):
                        self.win.statusbar.set_temp("语音播报失败，请查看日志")
                elif t == "ttsDone":
                    self.web.set_tts_state({"state": "done"})
        except tk.TclError:
            return
        self._tts_poll_after = self.root.after(80, self._poll_tts)

    def _push_tts_cache_state(self) -> None:
        """把当前文档缓存开关态回显给播放条（specs/40-功能域/03-TTS语音播报.md 「缓存」）。"""
        from actions import _doc_cache_id
        doc_id = _doc_cache_id(self)
        cfg = self.config.get("tts", {})
        on = bool(doc_id and doc_id in (cfg.get("cache_docs") or []))
        self.web.set_tts_state({"state": "cacheState", "on": on})

    def _send_ui_meta(self) -> None:
        """下发页面内菜单所需元数据（主题列表 + 当前状态，specs/30-数据与契约/00-桥协议.md 「外壳下行与事件」）。"""
        from core import theme as theme_mod
        layout = self.config.get("layout", {})
        ui_theme = layout.get("ui_theme", "system")
        try:
            from ui import win_chrome
            shell_dark = win_chrome.resolve_dark(ui_theme)
        except Exception:
            shell_dark = False
        try:
            doc_max_w = int(self.root.winfo_screenwidth() * 2 / 3)
        except Exception:
            doc_max_w = 1080
        font_cfg = self.config.get("font", {})
        reading_font = font_cfg.get("reading_family", "auto")
        if reading_font not in {f["id"] for f in theme_mod.READING_FONTS}:
            reading_font = "auto"
        self.web.set_ui_meta({
            "chrome": self.config.get("window", {}).get("chrome", "custom"),
            "themes": [{"id": t["id"], "name": t["name"]} for t in theme_mod.THEMES],
            "theme": self.theme_id,
            "recent": list(self.config.get("recent_files", []))[:10],
            "readingMode": layout.get("reading_mode", "auto"),
            "tocMode": layout.get("toc_mode", "auto"),
            "shellDark": shell_dark,
            "shellVars": theme_mod.shell_vars(self.theme_id),
            "docMaxWidth": doc_max_w,
            "readingFont": reading_font,
            "readingFonts": theme_mod.READING_FONTS,
            "readingFontCss": theme_mod.reading_font_css(reading_font),
        })

    def _init_content(self) -> None:
        from actions import open_file as _open_file, new_tab as _new_tab

        opened = False
        for arg in sys.argv[1:]:
            # specs/40-功能域/04-多格式文件查看.md：命令行/关联启动不再限定 .md，任意受支持类型都接
            if Path(arg).is_file():
                _open_file(self, arg)
                opened = True
                break

        if not opened:
            s = self.config.get("session", {})
            restored = False
            restored_paths: list[str] = []
            for p in s.get("open_tabs", [])[:8]:
                if Path(p).is_file():
                    _open_file(self, p)
                    restored_paths.append(p)
                    restored = True
            if restored:
                # 恢复上次活动标签（2026-11-02，specs/20-装载与标签/01-会话恢复.md 「恢复上限与 active_tab」）：按实际存在文件的
                # 顺序解析 active_tab，越界回退 0。修前只打开不定位，停在最后一个。
                from actions import select_tab_by_id
                ai = s.get("active_tab", 0)
                if not isinstance(ai, int) or not (0 <= ai < len(restored_paths)):
                    ai = 0
                target = str(restored_paths[ai])
                tab = next((t for t in self.sess.tabs
                            if t.path and str(t.path) == target), None)
                if tab is not None:
                    select_tab_by_id(self, tab_key(tab))
            else:
                # 零文档启动：展示开始页（不可编辑）；不再灌入欢迎文本
                self._empty_state()

    # ================================================================ 桥事件

    def _empty_state(self) -> None:
        """零文档状态：refresh_all 会把空列表推给页面（app.js 据此显示开始页），
        不创建未命名文档、不灌入欢迎文本。"""
        self._stat_pos = None
        self._section = None
        self.refresh_all()

    def _on_web_event(self, d: dict) -> None:
        stats = d.get("stats")
        if stats:
            self._update_stats(stats)
        for ev in d.get("events", []):
            t = ev.get("type")
            if t == "docChanged":
                self._on_doc_changed()
            elif t == "save":
                self.save()
            elif t == "saveAs":
                self.save_as()
            elif t == "open":
                self.open_dialog()
            elif t == "new":
                self.new_tab()
            elif t == "quit":
                self._quit()
            elif t == "selectTab":
                from actions import select_tab_by_id
                select_tab_by_id(self, ev["id"])
            elif t == "closeActive":
                from actions import close_active
                close_active(self)
            elif t == "openRecent":
                from actions import open_recent
                open_recent(self, ev.get("path") or "")
            elif t == "clearRecent":
                from actions import clear_recent
                clear_recent(self)
            elif t == "closeTab":
                from actions import close_tab_by_id
                close_tab_by_id(self, ev["id"])
            elif t == "clipboardSet":
                self._clipboard_set(ev["text"])
            elif t == "openExternal":
                self._open_external(ev.get("path") or "")
            elif t == "clipboardGet":
                self._clipboard_paste()
            elif t == "copyPlain":
                self.copy_as_plain_text()
            elif t == "exportHtml":
                self.export_html()
            elif t == "ttsPlay":
                from actions import speak
                speak(self, ev.get("scope") or "full", ev.get("text"))
            elif t == "ttsPause":
                self.tts.pause()
            elif t == "ttsResume":
                self.tts.resume()
            elif t == "ttsStop":
                from actions import speak_stop
                speak_stop(self)
            elif t == "ttsCacheToggle":
                from actions import tts_cache_toggle
                tts_cache_toggle(self)
            elif t == "ttsCacheManage":
                self.manage_tts_cache()
            elif t == "ttsChunkPlayed":
                # 背压确认（specs/40-功能域/03-TTS语音播报.md 「背压门控」）：JS 某块播放结束/出错，推进合成下一块
                self.tts.notify_chunk_played(ev.get("index", -1))
            elif t == "section":
                self._on_section(ev)
            elif t == "tocToggle":
                self._on_toc_toggle(ev)
            elif t == "toast":
                # 页面侧提示（如「文档过大，暂不支持编辑」）
                self.win.statusbar.set_temp(ev.get("text") or "")
            elif t == "theme":
                self.switch_theme(ev.get("id") or "paper")
            elif t == "readingMode":
                self.set_reading_mode(ev.get("mode") or "auto")
            elif t == "tocMode":
                self.set_toc_mode(ev.get("mode") or "auto")
            elif t == "readingFont":
                self.set_reading_font(ev.get("id") or "auto")
            elif t == "help":
                self.win._show_help()
            elif t == "about":
                self.win._show_about()
            elif t == "windowMin":
                self._win_min()
            elif t == "windowMax":
                self._win_max()
            elif t == "windowClose":
                self._quit()
            elif t == "windowDrag":
                self._win_drag()
            elif t == "windowResize":
                self._win_resize(ev.get("edge") or "")

    def _on_section(self, ev: dict) -> None:
        """阅读态滚动换章：刷新状态栏位置（specs/40-功能域/00-阅读渲染与长文档.md 「大纲索引唯一数据源」 消费点之一）。"""
        self._section = {
            "volume": ev.get("volume") or "",
            "chapter": ev.get("chapter") or "",
            "percent": ev.get("percent", 0),
        }
        self._update_status_tail()

    def _on_toc_toggle(self, ev: dict) -> None:
        """目录手动开关：记忆到配置（specs/30-数据与契约/01-配置字段.md 「目录侧栏配置」 逃生阀）。"""
        from core import config as config_mod
        visible = bool(ev.get("visible"))
        self.config.setdefault("layout", {})["toc_visible"] = visible
        config_mod.save(self.config)
        if hasattr(self, "_toc_var"):
            try:
                self._toc_var.set(visible)
            except Exception:
                pass

    def set_toc_visible(self, visible: bool) -> None:
        """菜单/快捷键入口：置显示状态并记忆。"""
        from core import config as config_mod
        self.config.setdefault("layout", {})["toc_visible"] = bool(visible)
        config_mod.save(self.config)
        self.web.set_toc_visible(bool(visible))

    def set_toc_mode(self, mode: str) -> None:
        """目录显示模式 auto|always|never（菜单入口，specs/30-数据与契约/01-配置字段.md 「目录侧栏配置」）。"""
        from core import config as config_mod
        m = mode if mode in ("auto", "always", "never") else "auto"
        self.config.setdefault("layout", {})["toc_mode"] = m
        config_mod.save(self.config)
        # 菜单选择视为用户显式动作：清除手动覆盖，令所选模式立即生效
        self.web.set_toc_mode(m, clear_manual=True)
        self._send_ui_meta()

    def _on_nav(self, kind: str, uri: str) -> None:
        if kind == "open_md":
            from actions import open_md_url
            open_md_url(self, uri)
        elif kind == "external":
            webbrowser.open(uri)

    def _on_doc_changed(self) -> None:
        tab = self.sess.active()
        if not tab:
            return
        tab.dirty = True
        tab_name = tab.name
        self._push_window_title(f"MD Viewer ● - {tab_name}")
        self._schedule_auto_save()

    def _clipboard_set(self, text: str) -> None:
        self.root.clipboard_clear()
        self.root.clipboard_append(text or "")

    def _open_external(self, path: str) -> None:
        """用系统默认程序打开（specs/40-功能域/04-多格式文件查看.md：不渲染的类型走这条路）。"""
        import os
        try:
            if not path or not Path(path).exists():
                self.win.statusbar.set_temp("文件不存在")
                return
            os.startfile(path)      # noqa: S606 - 用户显式点击
        except Exception:
            self.win.statusbar.set_temp("无法用系统程序打开")

    def _clipboard_paste(self) -> None:
        try:
            text = self.root.clipboard_get()
        except tk.TclError:
            return
        self.web.insert_text(text)

    # ================================================================ 文件/标签（转 actions）

    def tab_by_id(self, tab_id: int):
        for t in self.sess.tabs:
            if tab_key(t) == tab_id:
                return t
        return None

    def open_dialog(self) -> None:
        from actions import open_dialog as _open_dialog
        _open_dialog(self)

    def open_file(self, path: str) -> None:
        from actions import open_file as _open_file
        _open_file(self, path)

    def new_tab(self) -> None:
        from actions import new_tab as _new_tab
        _new_tab(self)

    def save(self) -> None:
        from actions import save as _save
        _save(self)

    def save_as(self) -> None:
        from actions import save_as as _save_as
        _save_as(self)

    def export_html(self) -> None:
        from actions import export_html as _export_html
        _export_html(self)

    def _quit(self) -> None:
        from actions import quit as _quit_app
        _quit_app(self)

    def quit(self) -> None:     # 菜单/快捷键入口名
        self._quit()

    # ================================================================ 自动保存

    def _schedule_auto_save(self) -> None:
        if self._save_timer:
            self.root.after_cancel(self._save_timer)
        self._save_timer = self.root.after(2000, self._auto_save)

    def _auto_save(self) -> None:
        self._save_timer = None
        tab = self.sess.active()
        if not self.config.get("auto_save", True):
            return
        if not tab or not tab.path or not tab.dirty:
            return
        from core import filetypes
        if not filetypes.is_text_like(tab.kind):
            return

        def _got(text):
            if not text or not text.strip():
                return
            try:
                from core import fileio
                fileio.write(tab.path, text, tab.encoding)
            except Exception:
                self.win.statusbar.set_temp("自动保存失败")
                return
            tab.dirty = False
            self.web.set_dirty(tab_key(tab), False)
            self._push_window_title(f"MD Viewer - {tab.name}")

        self.web.request_text(tab_key(tab), _got)

    # ================================================================ 复制纯文本

    def copy_as_plain_text(self) -> None:
        tab = self.sess.active()
        if not tab:
            return
        from core import filetypes
        if not filetypes.is_text_like(tab.kind):
            self.win.statusbar.set_temp("该文件类型不支持复制文本")
            return

        def _got(text):
            if text is None:
                return
            from services.plain_text import to_plain_text
            self._clipboard_set(to_plain_text(text))
            self.win.statusbar.set_temp("已复制纯文本")

        self.web.request_text(tab_key(tab), _got)

    # ================================================================ TTS（原生菜单代理，specs/40-功能域/03-TTS语音播报.md）

    def speak_full(self) -> None:
        from actions import speak
        speak(self, "full")

    def speak_stop_tts(self) -> None:
        from actions import speak_stop
        speak_stop(self)

    def tts_cache_toggle_proxy(self) -> None:
        from actions import tts_cache_toggle
        tts_cache_toggle(self)

    def manage_tts_cache(self) -> None:
        """缓存管理（specs/40-功能域/03-TTS语音播报.md 「缓存管理」）：查看占用、删单文档、清空，纯手动无自动删。"""
        import tkinter as tk2
        from tkinter import messagebox
        from services.tts import TTSController

        def human(n: int) -> str:
            return f"{n / 1024 / 1024:.1f} MB" if n >= 1024 * 1024 else f"{n / 1024:.0f} KB"

        def delete_sel():
            sel = listbox.curselection()
            if not sel:
                return
            doc_id = items[sel[0]]["doc_id"]
            removed = TTSController.cache_delete(doc_id)
            messagebox.showinfo("音频缓存", f"已删除「{doc_id}」的 {removed} 个音频文件", parent=dlg)
            dlg.destroy()

        def clear_all():
            if not messagebox.askyesno("音频缓存", "确定清空全部音频缓存？此操作不可撤销。", parent=dlg):
                return
            removed = TTSController.cache_clear()
            messagebox.showinfo("音频缓存", f"已清空 {removed} 个音频文件", parent=dlg)
            dlg.destroy()

        items = TTSController.cache_info()
        dlg = tk2.Toplevel(self.root)
        dlg.title("音频缓存管理")
        dlg.transient(self.root)
        dlg.resizable(False, False)
        tk2.Label(dlg, text="已缓存的音频（手动保留，不会自动清理）：").pack(
            anchor="w", padx=12, pady=(12, 4))
        listbox = tk2.Listbox(dlg, width=64, height=10)
        listbox.pack(padx=12, pady=4)
        if not items:
            listbox.insert(tk2.END, "（暂无缓存）")
        else:
            for it in items:
                import datetime
                try:
                    ts = datetime.datetime.fromtimestamp(it["mtime"]).strftime("%Y-%m-%d")
                except Exception:
                    ts = "?"
                listbox.insert(tk2.END, f"{it['doc_id']}  ·  {it['chunks']} 段 · "
                                        f"{human(it['bytes'])} · {ts}")
        btns = tk2.Frame(dlg)
        btns.pack(pady=(4, 12))
        tk2.Button(btns, text="删除选中", command=delete_sel).pack(side="left", padx=6)
        tk2.Button(btns, text="清空全部", command=clear_all).pack(side="left", padx=6)
        tk2.Button(btns, text="关闭", command=dlg.destroy).pack(side="left", padx=6)

    # ================================================================ 主题

    def switch_theme(self, theme_id: str) -> None:
        from core import config as config_mod
        from core import theme as theme_mod
        self.theme_id = theme_id
        self.config["theme"] = theme_id
        config_mod.save(self.config)
        self.win.apply_theme(theme_id)
        self.web.set_background(theme_mod.get(theme_id)["ui"]["bg"])
        self.web.set_theme(theme_mod.css_vars(theme_id))
        # 深色内容主题 → 深色 DWM 边框（消除 Win10 白边）
        if self.config.get("window", {}).get("chrome", "custom") == "custom":
            try:
                from ui import win_chrome
                win_chrome.refresh_theme(
                    self.root,
                    self.config.get("layout", {}).get("ui_theme", "system"),
                    content_dark=(theme_id == "midnight"))
                win_chrome.set_class_bg(
                    win_chrome._hwnd(self.root), theme_mod.get(theme_id)["ui"]["bg"])
            except Exception:
                pass
        self._send_ui_meta()
        self._update_status_tail()

    def set_reading_mode(self, mode: str) -> None:
        """排版模式（auto|book|doc）：菜单切换，记忆到配置。"""
        from core import config as config_mod
        self.config.setdefault("layout", {})["reading_mode"] = mode
        config_mod.save(self.config)
        self.web.set_reading_mode(mode)
        self._send_ui_meta()
        names = {"auto": "自动判别", "book": "书卷", "doc": "文档"}
        self.win.statusbar.set_temp(f"排版模式：{names.get(mode, mode)}")

    def set_reading_font(self, font_id: str) -> None:
        """阅读字体（specs/60-视觉与排版/01-主题与颜色.md 「字号与阅读字体」 / specs/30-数据与契约/01-配置字段.md 「阅读字体配置」）：菜单切换，记忆到配置。"""
        from core import config as config_mod
        from core import theme as theme_mod
        valid = {f["id"] for f in theme_mod.READING_FONTS}
        if font_id not in valid:
            font_id = "auto"
        self.config.setdefault("font", {})["reading_family"] = font_id
        config_mod.save(self.config)
        self._send_ui_meta()
        self.win.statusbar.set_temp(f"阅读字体：{theme_mod.reading_font_name(font_id)}")

    # ================================================================ 刷新

    def refresh_all(self) -> None:
        active = self.sess.active()
        items = [{"id": tab_key(t), "name": t.name,
                  "active": t is active} for t in self.sess.tabs]
        self.web.set_tabs(items)
        tab = active
        if tab:
            mark = " ●" if tab.dirty else ""
            self._push_window_title(f"MD Viewer{mark} - {tab.name}")
        else:
            self._push_window_title("MD Viewer")
        self._update_status_tail()
        self._push_tts_cache_state()  # 切标签/启动时回显缓存开关态（specs/40-功能域/03-TTS语音播报.md 「缓存」）

    def _update_stats(self, s: dict) -> None:
        self._last_stats = s
        self.win.statusbar.set_char_count(s["chars"], s["words"])
        self._stat_pos = (s["line"], s["col"])
        self._update_status_tail()

    def _update_status_tail(self) -> None:
        from core import theme as theme_mod
        tab = self.sess.active()
        if not tab:
            self.win.statusbar.set_mid("")
            self.win.statusbar.set_right("")
            return
        pos = getattr(self, "_stat_pos", None) or (1, 1)
        mid = f"{pos[0]}:{pos[1]}"
        sec = getattr(self, "_section", None)
        if sec and (sec["chapter"] or sec["volume"]):
            loc = " · ".join([x for x in (sec["volume"], sec["chapter"]) if x])
            mid = f"{mid}   ·   {loc} · {sec['percent']}%"
        self.win.statusbar.set_mid(mid)
        parts = [tab.encoding, theme_mod.get(self.theme_id)["name"]]
        self.win.statusbar.set_right(" | ".join(parts))

    def run(self) -> None:
        self.root.mainloop()


if __name__ == "__main__":
    import ctypes
    import traceback

    def _log_path() -> Path:
        """诊断日志落点：便携版在 exe 同级，源码模式在 src 同级。"""
        base = Path(sys.executable).resolve().parent if getattr(sys, "frozen", False) \
            else Path(__file__).resolve().parent
        return base.joinpath("md-viewer-error.log")

    def _crash_log(exc_lines: str) -> None:
        try:
            _log_path().write_text(exc_lines, encoding="utf-8")
        except Exception:
            pass

    def _guarded() -> None:
        try:
            _trace("have_runtime 检测前")
            ok, reason, detail = webview_available()
            if not ok:
                _trace(f"WebView2 检测失败 reason={reason}")
                if detail:                      # 「启动期能力检测必须报真话」②：装配失败必须落盘
                    _crash_log(detail)
                from tkinter import messagebox
                r = tk.Tk()
                r.withdraw()
                if reason == "missing":
                    messagebox.showerror(
                        "MD Viewer",
                        "未检测到 WebView2 运行时，无法启动。\n\n"
                        "请安装 Microsoft Edge WebView2（Evergreen）：\n"
                        "https://developer.microsoft.com/microsoft-edge/webview2/\n\n"
                        "（若已安装仍见此提示，可能是 .NET Framework 低于 4.6.2。）")
                else:
                    messagebox.showerror(
                        "MD Viewer",
                        "运行时装配失败（CLR / pythonnet 初始化未通过），无法启动。\n\n"
                        f"诊断日志：{_log_path()}\n\n"
                        "这不是「没装 WebView2」——WebView2 可能已安装，"
                        "是 Python 侧的 .NET 装配坏了。")
                r.destroy()
                sys.exit(EXIT_NO_WEBVIEW2 if reason == "missing"
                         else EXIT_RUNTIME_BROKEN)
            _trace("runtime OK，建 Tk root")
            root = tk.Tk()
            # specs/10-架构/02-启动时序.md 「窗口外壳与自绘标题栏」 ④：建窗后第一件事就是隐藏 + 全透明。
            # 实测（10ms 采样）：Tk 在后续 title/iconbitmap 等调用之间就会把
            # 默认尺寸（约 216×239）的窗口映射上屏，晚一步 withdraw 就闪小框。
            try:
                root.withdraw()
                root.attributes("-alpha", 0.0)
            except tk.TclError:
                pass
            _trace("Tk root OK，初始化 App")
            App(root)
            _trace("App 初始化完成，进 mainloop")
            root.mainloop()
        except Exception:
            _crash_log(traceback.format_exc())
            raise

    # WebView2 是 STA COM 组件：必须在导入 clr/tkinter 之前把主线程注册为
    # STA（hr=0 S_OK / 1 S_FALSE 均可）。禁止改到 CLR 托管线程里跑
    # Tk.mainloop——会在 dooneevent 处触发 PyEval_RestoreThread 崩溃。
    try:
        _hr = ctypes.oledll.ole32.CoInitializeEx(None, 0x2)  # COINIT_APARTMENTTHREADED
    except Exception:
        _hr = -1

    _guarded()
