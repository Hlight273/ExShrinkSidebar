"use strict";
const $ = (q) => document.querySelector(q),
  body = document.body,
  dialog = $("dialog"),
  stage = $("#stage"),
  scene = $("#scene");
const esc = (s) =>
  String(s)
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll('"', "&quot;");
const icon = (k) => fluentIcons[k] || "",
  btn = (id, name, k = "", style = "", disabled = false) =>
    `<button type="button" data-act="${id}" title="${name}" aria-label="${name}" class="${style}" ${disabled ? "disabled" : ""}>${icon(k)}${style.includes("icon") ? "" : name}</button>`;
// 与已有关闭图标同源的 Fluent UI System Icons 1.1.310，许可见 assets/Fluent-LICENSE。
Object.assign(fluentIcons, {
  minus: '<svg width="20" height="20" viewBox="0 0 20 20" xmlns="http://www.w3.org/2000/svg"><path d="M3 10c0-.28.22-.5.5-.5h13a.5.5 0 0 1 0 1h-13A.5.5 0 0 1 3 10Z"/></svg>',
  square: '<svg width="20" height="20" viewBox="0 0 20 20" xmlns="http://www.w3.org/2000/svg"><path d="M3 6a3 3 0 0 1 3-3h8a3 3 0 0 1 3 3v8a3 3 0 0 1-3 3H6a3 3 0 0 1-3-3V6Zm3-2a2 2 0 0 0-2 2v8c0 1.1.9 2 2 2h8a2 2 0 0 0 2-2V6a2 2 0 0 0-2-2H6Z"/></svg>',
  restore: '<svg width="20" height="20" viewBox="0 0 20 20" xmlns="http://www.w3.org/2000/svg"><path d="M6.09 4H5.05A2.5 2.5 0 0 1 7.5 2H14a4 4 0 0 1 4 4v6.5a2.5 2.5 0 0 1-2 2.45v-1.04c.58-.2 1-.76 1-1.41V6a3 3 0 0 0-3-3H7.5c-.65 0-1.2.42-1.41 1ZM4.5 5A2.5 2.5 0 0 0 2 7.5v8A2.5 2.5 0 0 0 4.5 18h8a2.5 2.5 0 0 0 2.5-2.5v-8A2.5 2.5 0 0 0 12.5 5h-8ZM3 7.5C3 6.67 3.67 6 4.5 6h8c.83 0 1.5.67 1.5 1.5v8c0 .83-.67 1.5-1.5 1.5h-8A1.5 1.5 0 0 1 3 15.5v-8Z"/></svg>',
});
// 离线预览只切换页面内窗口状态，主窗关闭沿用放弃布局草稿的流程。
function captionControls(host) {
  const collapsed = host.classList.contains("collapsed");
  const expanded = host.classList.contains("expanded");
  return '<div class="caption-controls">' +
    btn("fold", collapsed ? "还原" : "最小化", collapsed ? "restore" : "minus", "icon") +
    btn("expand", expanded && !collapsed ? "向下还原" : "最大化", expanded && !collapsed ? "restore" : "square", "icon") +
    btn(host === dialog ? "close" : "cancel", "关闭", "x", "icon dismiss") + "</div>";
}
const sep = '<i class="sep"></i>',
  space = '<div class="spacer"></div>';
// 画布中的应用标志只标识模拟数据，不从本机读取图标。
const logos = [
  '<path fill="#1487dc" d="M2 9l4-3 24 19v6z"/><path fill="#0066b8" d="M2 23l4 3L30 7V1z"/><path fill="#20a5ee" d="M22 4l8-3v30l-8-3z"/>',
  '<path fill="#e99c12" d="M1 5h12l4 4h14v18H1z"/><path fill="#fff1c6" d="M3 10h26v15H3z"/><rect x="1" y="12" width="30" height="16" rx="2" fill="#ffca3b"/>',
  '<circle cx="16" cy="16" r="15" fill="#fbbc04"/><path fill="#ea4335" d="M3 8.5a15 15 0 0 1 26 0H16v8l-6 3z"/><path fill="#34a853" d="M3 8.5a15 15 0 0 0 13 22.5l7-12-12 1z"/><circle cx="16" cy="16" r="7" fill="#4285f4" stroke="white" stroke-width="1.5"/>',
  '<rect x="1" y="4" width="30" height="24" rx="4" fill="#283040"/><path d="M6 10l6 6-6 6m10 0h9" fill="none" stroke="white" stroke-width="2"/>',
  '<rect x="5" y="2" width="22" height="28" rx="3" fill="#27a8db"/><path stroke="#fff" stroke-width="2" d="M9 10h14M9 16h14M9 22h10"/>',
];
const logo = (w) =>
  `<svg class="app" viewBox="0 0 32 32">${logos[w.type]}</svg>`;
// 每台模拟屏幕按物理像素定义，任务栏不参与排布。
const screens = [
  { W: 2560, H: 1440, edge: "bottom", bar: 40 },
  { W: 1920, H: 1080, edge: "left", bar: 64 },
];
// 坐标、吸附、分区共用可用区；自动隐藏时 bar 为零，不人为扣减。
for (const s of screens) {
  s.vertical = ["left", "right"].includes(s.edge);
  s.w = s.W - (s.vertical ? s.bar : 0);
  s.h = s.H - (s.vertical ? 0 : s.bar);
}
const colors = [
  "#3982f5",
  "#e69b23",
  "#18ad88",
  "#9b73eb",
  "#ec6587",
  "#149fc5",
];
const examples = [
  ["VS Code", 0, "Code.exe", 0, 0, 1536, 1400],
  ["项目目录", 1, "D:\\Projects", 1536, 0, 1024, 700],
  ["Chrome", 2, "chrome.exe", 1536, 700, 1024, 700],
  ["终端", 3, "wt.exe", 0, 0, 1280, 700],
  ["记事本", 4, "notepad.exe", 100, 120, 900, 750],
  ["素材目录", 1, "D:\\Assets", 600, 250, 1080, 760],
].map(([name, type, path, x, y, w, h], id) => ({
  id,
  name,
  type,
  path,
  x,
  y,
  w,
  h,
  m: 0,
  normal: id === 4 ? [x, y, w, h] : null,
  ratio: false,
}));
// 还原矩形仅在最大化时保留，画布始终使用实际显示矩形。
{
  const note = examples[4];
  Object.assign(note, { x: 0, y: 0, w: screens[0].w, h: screens[0].h });
}
const defaults = { toggle: true, effect: "最小化", group: "默认组", strategy: "跟随收起方式" };
let draft = {
    name: "开发环境",
    wins: structuredClone(examples.slice(0, 3)),
    settings: { ...defaults, exclusive: true },
  },
  layouts = [structuredClone(draft)],
  saved = structuredClone(layouts),
  index = 0;
let selection = [0],
  past = [],
  future = [],
  dual = false,
  snap = true,
  zoom = 1,
  pan = [0, 0],
  frames = [],
  drag = null,
  timer;
const current = () => draft.wins.find((w) => w.id === selection[0]),
  chosen = () => draft.wins.filter((w) => selection.includes(w.id)),
  visible = () => draft.wins.filter((w) => dual || !w.m);
const clamp = (n, min, max) => Math.max(min, Math.min(max, n)),
  pct = (n) => +(n * 100).toFixed(2);
const rect = (x, y, w, h) =>
  `left:${x}px;top:${y}px;width:${w}px;height:${h}px`;
const box = (w) => [w.x, w.y, w.w, w.h],
  geometry = (w, [x, y, width, height]) =>
    Object.assign(w, { x, y, w: width, h: height });
function limit(w) {
  const s = screens[w.m];
  w.w = clamp(Math.round(w.w), 160, s.w);
  w.h = clamp(Math.round(w.h), 100, s.h);
  w.x = clamp(Math.round(w.x), 0, s.w - w.w);
  w.y = clamp(Math.round(w.y), 0, s.h - w.h);
}
function moveScreen(w, m) {
  const a = screens[w.m],
    b = screens[m];
  if (w.ratio)
    geometry(
      w,
      box(w).map((n, i) => n * (i % 2 ? b.h / a.h : b.w / a.w)),
    );
  w.m = m;
  limit(w);
}
function notice(text) {
  let o = $("output");
  o.textContent = text;
  o.hidden = false;
  clearTimeout(timer);
  timer = setTimeout(() => (o.hidden = true), 2600);
}
// 一次连续手势只在松手时形成一个历史记录。
function commit(before) {
  if (JSON.stringify(before) !== JSON.stringify(draft)) {
    past.push(before);
    if (past.length > 80) past.shift();
    future = [];
  }
  render();
}
function edit(fn) {
  let before = structuredClone(draft);
  fn();
  commit(before);
}
function render() {
  selection = selection.filter((id) => draft.wins.some((w) => w.id === id));
  $("#head").innerHTML =
    `<div class="brand">${icon("panels-top-left")}</div><strong>桌面布局</strong><span class="path muted">/</span><span class="path elide">${esc(draft.name)}</span>${space}${btn("config", "配置编辑器", "list-tree", "wide")}${btn("runtime", "运行布局", "monitor", "icon")}${btn("settings", "高级设置", "settings-2", "outline")}${sep}${btn("theme", "切换主题", body.classList.contains("dark") ? "sun" : "moon", "icon")}${btn("focus", "切换专注视图", "maximize", "icon narrow")}${captionControls(body)}`;
  $("#tools").innerHTML =
    btn("list", "窗口列表", "panel-left", "icon") +
    sep +
    btn("templates", "布局模板", "panels-top-left") +
    btn("align", "对齐与分布", "layers", "", selection.length < 2) +
    sep +
    btn("undo", "撤销", "rotate-ccw", "icon", !past.length) +
    btn("redo", "重做", "rotate-ccw", "icon redo", !future.length) +
    sep +
    btn("snap", "吸附", "sliders-horizontal", snap ? "on" : "") +
    space +
    btn("dual", dual ? "双屏模拟" : "单屏模拟", "monitor", "outline") +
    sep +
    btn("props", "窗口属性", "panel-right", "icon");
  $("#list").innerHTML =
    `<h2>窗口列表 <span class="count">${draft.wins.length}</span>${space}${btn("add", "添加窗口", "plus", "icon")}</h2>` +
    draft.wins.map((w) =>
      `<div class="item ${selection.includes(w.id) ? "on" : ""}" data-row="${w.id}" draggable="true" title="${esc(w.name)}">
        <i class="grip">${icon("grip-vertical")}</i>${logo(w)}<div class="label"><b>${esc(w.name)}</b><small>屏 ${w.m + 1} · ${w.m && !dual ? "未连接" : w.normal ? "最大化" : w.w + " × " + w.h}</small></div>
        <i class="dot" style="--c:${colors[w.id % 6]}"></i>${btn("detail:" + w.id, "编辑参数", "pencil", "icon")}</div>`
    ).join("") +
    `<div class="bottom">${btn("capture", "从桌面添加", "monitor", "outline")}</div>`;
  $("#foot").innerHTML =
    `<span class="row">${icon("monitor")}${dual ? 2 : 1} 台显示器</span>${sep}<span>${visible().length} 个窗口</span>${space}<span class="muted wide">离线预览 · 模拟数据</span>${btn("cancel", "取消", "", "outline")}${btn("save", "确定", "", "primary")}`;
  properties();
  draw();
}
function properties() {
  const w = current(),
    p = $("#props");
  p.innerHTML = '<div class="block"><h2>窗口属性</h2></div>';
  if (!w || selection.length > 1) {
    p.innerHTML +=
      '<div class="block">' +
      (w
        ? "已选 " +
          selection.length +
          " 个窗口" +
          btn("align", "对齐与分布", "layers", "outline")
        : "未选择窗口") +
      "</div>";
    return;
  }
  let s = screens[w.m],
    a = box(w),
    r = a.map((v, i) => pct(v / (i % 2 ? s.h : s.w))),
    fields = a.map(
      (v, i) =>
        `<label class="field"><span>${"XYWH"[i]}</span><input aria-label="${["横向位置", "纵向位置", "宽度", "高度"][i]}" data-field="${i}" type="number" step="any" value="${w.ratio ? r[i] : v}"><span>${w.ratio ? "%" : "px"}</span></label>`,
    );
  const section = (name, html) =>
    `<div class="block"><h3>${name}</h3>${html}</div>`;
  p.innerHTML += `<div class="block"><div class="identity">${logo(w)}<div class="label"><b>${esc(w.name)}</b><small>${w.type === 1 ? "文件夹窗口" : "应用窗口"}</small></div>${btn("detail:" + w.id, "编辑参数", "pencil", "icon")}</div><select aria-label="目标显示器" id="monitor">${screens.map((s, i) => `<option value="${i}" ${i === w.m ? "selected" : ""} ${i && !dual ? "disabled" : ""}>显示器 ${i + 1}${i && !dual ? "（未连接）" : ""} · ${s.W} × ${s.H}</option>`).join("")}</select></div>`;
  const summary = w.ratio
    ? [["像素位置", `X ${a[0]}　Y ${a[1]}`], ["像素尺寸", `${a[2]} × ${a[3]} px`]]
    : [["相对位置", `X ${r[0]}%　Y ${r[1]}%`], ["相对尺寸", `${r[2]}% × ${r[3]}%`]];
  p.innerHTML +=
    section(
      "位置与尺寸",
      `<div class="tabs" role="group" aria-label="单位">
        <button data-act="px" aria-pressed="${!w.ratio}">固定像素</button>
        <button data-act="ratio" aria-pressed="${w.ratio}">比例</button>
      </div><div class="pair">${fields.join("")}</div>
      <div class="readout muted">${summary.map(([name,value]) => `<span>${name}</span><span>${value}</span>`).join("")}</div>
      <label class="checkline"><input id="max-window" type="checkbox" ${w.normal ? "checked" : ""}>最大化</label>`,
    ) +
    section(
      "快捷定位",
      '<div class="nine">' +
        ["左上", "居上", "右上", "居左", "居中", "居右", "左下", "居下", "右下"]
          .map(
            (t, i) =>
              `<button title="${t}" aria-label="${t}" data-act="pos:${i}"><i style="place-items:${["start", "center", "end"][Math.floor(i / 3)]} ${["start", "center", "end"][i % 3]}"></i></button>`,
          )
          .join("") +
        "</div>",
    ) +
    section(
      "快捷尺寸",
      ["宽", "高"]
        .map(
          (t, j) =>
            '<div class="fractions">' +
            t +
            ["¼", "⅓", "½", "⅔", "全"]
              .map((v, i) => `<button data-act="size:${j * 5 + i}" title="${t}度 · ${v}" aria-label="${t}度 · ${v}">${v}</button>`)
              .join("") +
            "</div>",
        )
        .join(""),
    );
}

function draw() {
  const W = stage.clientWidth,
    H = stage.clientHeight,
    gap = dual ? 36 : 0,
    total = dual ? 4480 : 2560,
    fit = Math.max(
      0.025,
      Math.min((W - gap - Math.min(104, W * 0.15)) / total, (H - 180) / 1440),
    ),
    k = fit * zoom;
  let left = (W - total * k - gap) / 2 + pan[0],
    top = (H - 1440 * k) / 2 + pan[1];
  frames = screens.slice(0, dual ? 2 : 1).map((s, m) => ({
    ...s,
    k,
    left: left + (m ? 2560 * k + gap : 0),
    top: top + ((1440 - s.H) * k) / 2,
  }));
  scene.innerHTML = frames
    .map((f, m) => {
      const thickness = f.bar * k, label = `任务栏 · ${f.bar} px`;
      f.x = f.left + (f.edge === "left" ? thickness : 0);
      f.y = f.top + (f.edge === "top" ? thickness : 0);
      const bar = f.bar ? `<div class="taskbar ${f.edge}" title="${label}"
        style="${f.vertical ? "width" : "height"}:${thickness}px">${thickness >= 15 && (f.vertical ? f.H : f.W) * k >= 100 ? label : ""}</div>` : "";
      return `<div class="screen" style="${rect(f.left, f.top, f.W * k, f.H * k)}">
        <div class="caption">${icon("monitor")}<b>显示器 ${m + 1}</b>${f.W * k > 215 ? f.W + " × " + f.H : ""}${m || f.W * k < 250 ? "" : '<span class="pill">主屏</span>'}
          ${thickness > 0 && thickness < 15 && f.W * k > 360 ? label : ""}</div>${bar}</div>`;
    })
    .join("");
  const wins = visible();
  scene.innerHTML += wins
    .map((w) => {
      const f = frames[w.m],
        active = selection.includes(w.id),
        over = wins.some(
          (b) =>
            b !== w &&
            w.m === b.m &&
            w.x < b.x + b.w &&
            w.x + w.w > b.x &&
            w.y < b.y + b.h &&
            w.y + w.h > b.y,
        );
      const handles =
        active && selection.length === 1
          ? ["nw", "n", "ne", "w", "e", "sw", "s", "se"]
              .map(
                (d) =>
                  `<i data-dir="${d}" class="handle" style="cursor:${d}-resize;left:${d.includes("w") ? 0 : d.includes("e") ? 100 : 50}%;top:${d.includes("n") ? 0 : d.includes("s") ? 100 : 50}%"></i>`,
              )
              .join("")
          : "";
      return `<div data-win="${w.id}" class="win ${active ? "active" : ""} ${over ? "overlap" : ""}" style="--c:${colors[w.id % 6]};${rect(f.x + w.x * k, f.y + w.y * k, w.w * k, w.h * k)}" title="${esc(w.name)}${over ? " · 存在重叠" : ""}"><div class="bar"><i></i><i></i><i></i></div><div class="center">${logo(w)}<b class="elide">${esc(w.name)}</b><small>${w.w} × ${w.h} px</small></div>${handles}</div>`;
    })
    .join("");
  $("#zoom").innerHTML =
    btn("minus", "缩小", "", "icon") +
    "<span>" +
    Math.round(zoom * 100) +
    "%</span>" +
    btn("plus", "放大", "plus", "icon") +
    sep +
    btn("fit", "适应画布", "maximize", "icon");
}
const point = (e) => {
  let r = stage.getBoundingClientRect();
  return [e.clientX - r.left, e.clientY - r.top];
};
const target = ([x, y]) =>
  frames.findIndex(
    (f) => x >= f.x && y >= f.y && x <= f.x + f.w * f.k && y <= f.y + f.h * f.k,
  );
function choose(id, ctrl) {
  selection = ctrl
    ? selection.includes(id)
      ? selection.filter((i) => i !== id)
      : [id, ...selection]
    : [id];
  render();
}
stage.onpointerdown = (e) => {
  if (e.target.closest("#zoom") || e.button === 2) return;
  const [x, y] = point(e),
    el = e.target.closest(".win");
  if (e.button === 1) {
    e.preventDefault();
    drag = { x, y, pan: [...pan] };
  } else if (el) {
    const id = +el.dataset.win;
    if (e.ctrlKey) return choose(id, true);
    if (e.altKey) {
      const ids = document
        .elementsFromPoint(e.clientX, e.clientY)
        .filter((n) => n.matches(".win"))
        .map((n) => +n.dataset.win)
        .sort((a, b) => a - b);
      if (ids.length > 1)
        return choose(ids[(ids.indexOf(selection[0]) + 1) % ids.length]);
    }
    if (!selection.includes(id)) selection = [id];
    if (chosen().some((w) => w.m !== current().m))
      selection = [id];
    drag = {
      x,
      y,
      before: structuredClone(draft),
      dir: e.target.dataset.dir || "",
      original: structuredClone(chosen()),
    };
    render();
  } else drag = { x, y, marquee: true, prev: e.ctrlKey ? selection : [] };
  stage.setPointerCapture(e.pointerId);
};
// 吸附按画布像素判断距离，保证缩放后鼠标命中范围稳定。
function magnet(w, axis, dir) {
  const f = frames[w.m],
    size = axis === "x" ? "w" : "h",
    start = axis === "x" ? "w" : "n",
    end = axis === "x" ? "e" : "s";
  if (dir && !dir.includes(start) && !dir.includes(end)) return;
  let guides = [0, 1 / 4, 1 / 3, 1 / 2, 2 / 3, 3 / 4, 1].map(
    (v) => v * f[size],
  );
  for (const b of visible())
    if (b !== w && b.m === w.m) guides.push(b[axis], b[axis] + b[size]);
  let dist = 7 / f.k,
    line;
  for (const pos of dir ? [dir.includes(start) ? 0 : 1] : [0, 1, 0.5])
    for (const g of guides) {
      let d = g - w[axis] - pos * w[size];
      if (Math.abs(d) < Math.abs(dist)) {
        dist = d;
        line = g;
      }
    }
  if (line === undefined) return "";
  if (!dir || dir.includes(start)) w[axis] += dist;
  if (dir) w[size] += dir.includes(start) ? -dist : dist;
  return (
    '<i class="guide" style="' +
    (axis === "x"
      ? rect(f.x + line * f.k, f.y, 1, f.h * f.k)
      : rect(f.x, f.y + line * f.k, f.w * f.k, 1)) +
    '"></i>'
  );
}
stage.onpointermove = (e) => {
  if (!drag) return;
  const [x, y] = point(e),
    d = drag,
    X = x - d.x,
    Y = y - d.y;
  if (d.pan) {
    pan = [d.pan[0] + X, d.pan[1] + Y];
    return draw();
  }
  if (d.marquee) {
    const a = Math.min(x, d.x),
      b = Math.min(y, d.y);
    selection = [
      ...new Set([
        ...d.prev,
        ...visible()
          .filter((w) => {
            const f = frames[w.m];
            return (
              f.x + w.x * f.k < a + Math.abs(X) &&
              f.x + (w.x + w.w) * f.k > a &&
              f.y + w.y * f.k < b + Math.abs(Y) &&
              f.y + (w.y + w.h) * f.k > b
            );
          })
          .map((w) => w.id),
      ]),
    ];
    draw();
    scene.insertAdjacentHTML(
      "beforeend",
      '<i class="marquee" style="' +
        rect(a, b, Math.abs(X), Math.abs(Y)) +
        '"></i>',
    );
    return;
  }
  if (!d.moved && Math.hypot(X, Y) < 3) return;
  d.moved = true;
  const a = d.original,
    f = frames[a[0].m],
    dir = d.dir;
  let dx = X / f.k,
    dy = Y / f.k,
    lines = "";
  if (a.length > 1) {
    dx = clamp(
      dx,
      -Math.min(...a.map((w) => w.x)),
      f.w - Math.max(...a.map((w) => w.x + w.w)),
    );
    dy = clamp(
      dy,
      -Math.min(...a.map((w) => w.y)),
      f.h - Math.max(...a.map((w) => w.y + w.h)),
    );
  }
  for (const orig of a) {
    const w = draft.wins.find((b) => b.id === orig.id);
    Object.assign(w, orig, { normal: null });
    if (dir) {
      if (dir.includes("w")) {
        w.x = clamp(w.x + dx, 0, w.x + w.w - 160);
        w.w += orig.x - w.x;
      }
      if (dir.includes("n")) {
        w.y = clamp(w.y + dy, 0, w.y + w.h - 100);
        w.h += orig.y - w.y;
      }
      if (dir.includes("e")) w.w = Math.min(w.w + dx, f.w - w.x);
      if (dir.includes("s")) w.h = Math.min(w.h + dy, f.h - w.y);
    } else {
      let m = target([x, y]);
      if (m >= 0 && m !== w.m && a.length === 1) {
        moveScreen(w, m);
        let t = frames[m];
        w.x =
          (x - t.x) / t.k - ((d.x - f.x - orig.x * f.k) / (orig.w * f.k)) * w.w;
        w.y =
          (y - t.y) / t.k - ((d.y - f.y - orig.y * f.k) / (orig.h * f.k)) * w.h;
      } else {
        w.x += dx;
        w.y += dy;
      }
    }
    if (snap && !e.altKey && a.length === 1)
      lines += magnet(w, "x", dir) + magnet(w, "y", dir);
    limit(w);
  }
  properties();
  draw();
  scene.insertAdjacentHTML("beforeend", lines);
};
function finish(cancel) {
  if (!drag) return;
  const d = drag;
  drag = null;
  if (cancel) {
    if (d.before) draft = d.before;
    if (d.pan) pan = d.pan;
    if (d.prev) selection = d.prev;
  }
  if (d.before && !cancel) commit(d.before);
  else render();
}
stage.onpointerup = () => finish(false);
stage.onlostpointercapture = () => finish(true);
stage.onpointercancel = () => finish(true);
stage.onwheel = (e) => {
  e.preventDefault();
  if (!drag) {
    zoom = clamp(zoom * (e.deltaY > 0 ? 0.9 : 1.1), 0.25, 4);
    draw();
  }
};
$("#list").ondragstart = (e) =>
  e.dataTransfer.setData("text/plain", e.target.dataset.row);
// 列表顺序只影响请求和模板分配；不移动已有窗口。
$("#list").ondragover = (e) => {
  const row = e.target.closest(".item");
  if (!row) return;
  e.preventDefault();
  const bounds = row.getBoundingClientRect();
  row.dataset.drop = e.clientY < bounds.top + bounds.height / 2 ? "before" : "after";
};
$("#list").ondragleave = (e) => {
  const row = e.target.closest(".item");
  if (row && !row.contains(e.relatedTarget)) delete row.dataset.drop;
};
$("#list").ondragend = () => render();
$("#list").ondrop = (e) => {
  e.preventDefault();
  const row = e.target.closest(".item"),
    source = draft.wins.find((v) => String(v.id) === e.dataTransfer.getData("text/plain")),
    dest = row && draft.wins.find((v) => v.id === +row.dataset.row);
  if (!source || !dest || source === dest) return;
  edit(() => {
    draft.wins.splice(draft.wins.indexOf(source), 1);
    draft.wins.splice(draft.wins.indexOf(dest) + Number(row.dataset.drop === "after"), 0, source);
    selection = [source.id];
  });
};
$("#list").oncontextmenu = (e) => {
  const row = e.target.closest(".item");
  if (!row) return;
  e.preventDefault();
  const id = +row.dataset.row;
  choose(id);
  popup(esc(current().name),
    btn("detail:" + id, "编辑窗口参数", "pencil", "outline") +
    btn("copy:" + id, "复制窗口", "copy", "outline") +
    btn("delete:" + id, "删除窗口", "trash-2", "outline"));
};
stage.ondragover = (e) => e.preventDefault();
stage.ondrop = (e) => {
  e.preventDefault();
  let p = point(e),
    m = target(p),
    w = draft.wins.find(
      (w) => String(w.id) === e.dataTransfer.getData("text/plain"),
    );
  if (!w || m < 0) return;
  edit(() => {
    moveScreen(w, m);
    w.normal = null;
    w.x = (p[0] - frames[m].x) / frames[m].k - w.w / 2;
    w.y = (p[1] - frames[m].y) / frames[m].k - w.h / 2;
    limit(w);
    selection = [w.id];
  });
};
$("#list").onmouseover = (e) => {
  const row = e.target.closest(".item");
  for (const el of scene.querySelectorAll(".win"))
    el.classList.toggle("highlight", row?.dataset.row === el.dataset.win);
};
$("#list").onmouseleave = () =>
  scene
    .querySelectorAll(".highlight")
    .forEach((n) => n.classList.remove("highlight"));
document.onchange = (e) => {
  const el = e.target,
    w = current(),
    i = +el.dataset.field;
  if (dialog.open) return;
  if (el.id === "max-window") return edit(() => {
    if (el.checked) {
      w.normal = box(w);
      geometry(w, [0, 0, screens[w.m].w, screens[w.m].h]);
    } else {
      geometry(w, w.normal);
      w.normal = null;
    }
  });
  if (el.id === "monitor") edit(() => {
    if (w.normal) geometry(w, w.normal);
    moveScreen(w, +el.value);
    if (w.normal) {
      w.normal = box(w);
      geometry(w, [0, 0, screens[w.m].w, screens[w.m].h]);
    }
  });
  if (Number.isInteger(i)) {
    const s = screens[w.m],
      n = el.valueAsNumber * (w.ratio ? (i % 2 ? s.h : s.w) / 100 : 1),
      a = box(w);
    a[i] = Math.round(n);
    if (
      !Number.isFinite(n) ||
      a[0] < 0 ||
      a[1] < 0 ||
      a[2] < 160 ||
      a[3] < 100 ||
      a[0] + a[2] > s.w ||
      a[1] + a[3] > s.h
    ) {
      notice("超出工作区或小于最小尺寸 160 × 100 px");
      properties();
      return;
    }
    edit(() => { w.normal = null; geometry(w, a); });
  }
};

// 模板使用相邻分界点取整，三等分时最后一列也能贴边。
const grid = (cols, rows) =>
  Array.from({ length: cols * rows }, (_, i) => [
    (i % cols) / cols,
    Math.floor(i / cols) / rows,
    1 / cols,
    1 / rows,
  ]);
const templates = {
  全屏: grid(1, 1),
  左右平分: grid(2, 1),
  上下平分: grid(1, 2),
  四宫格: grid(2, 2),
  左一右二: [
    [0, 0, 0.5, 1],
    [0.5, 0, 0.5, 0.5],
    [0.5, 0.5, 0.5, 0.5],
  ],
  左二右一: [
    [0, 0, 0.5, 0.5],
    [0.5, 0, 0.5, 1],
    [0, 0.5, 0.5, 0.5],
  ],
  三列平分: grid(3, 1),
  三行平分: grid(1, 3),
};
const tile = (arr) =>
  '<span class="tile">' +
  arr
    .map(
      ([x, y, w, h]) =>
        `<i style="left:${100 * x}%;top:${100 * y}%;width:${100 * w}%;height:${100 * h}%"></i>`,
    )
    .join("") +
  "</span>";
function popup(title, html, submit, label = "确定") {
  dialog.classList.remove("expanded", "collapsed");
  dialog.innerHTML = `<form><header><h2 id="popup-title">${title}</h2>${space}${captionControls(dialog)}</header><div class="content">${html}</div>${submit ? "<footer>" + btn("close", "取消", "", "outline") + '<button class="primary">' + label + "</button></footer>" : ""}</form>`;
  dialog.querySelector("form").onsubmit = (e) => {
    e.preventDefault();
    if (submit && submit(Object.fromEntries(new FormData(e.target))) !== false)
      dialog.close();
  };
  if (!dialog.open) dialog.showModal();
}
const check = (id, text, value) =>
  `<label class="checkline"><input type="checkbox" name="${id}" ${value ? "checked" : ""}>${text}</label>`;
const field = (id, text, value = "", required = false) =>
  `<label>${text}<input name="${id}" value="${esc(value)}" ${required ? 'required pattern=".*\\S.*"' : ""}></label>`;
const select = (id, text, list, value) =>
  `<label>${text}<select name="${id}">${list.map((v) => `<option ${v === value ? "selected" : ""}>${esc(v)}</option>`).join("")}</select></label>`;
// 独立的说明按钮不放在表单标签内，避免展开说明时误切换选项。
const explained = (control, name, description) =>
  `<div class="explained">${control}
    <button class="hint" type="button" popovertarget="help-${name}" aria-label="${name}说明" aria-describedby="help-${name}">
      <span aria-hidden="true">i</span>
    </button>
    <div class="bubble" popover="auto" id="help-${name}"><p>${description}</p></div></div>`;

// 气泡在顶层显示，不占用表单空间。靠近底部时向上弹出，尖角仍指向按钮。
dialog.addEventListener("toggle", (event) => {
  const bubble = event.target;
  if (!bubble.matches(".bubble:popover-open")) return;
  const anchor = bubble.previousElementSibling.getBoundingClientRect();
  const center = anchor.left + anchor.width / 2;
  const left = clamp(center - bubble.offsetWidth / 2, 12, innerWidth - bubble.offsetWidth - 12);
  const above = anchor.bottom + bubble.offsetHeight + 20 > innerHeight && anchor.top > innerHeight - anchor.bottom;
  bubble.classList.toggle("above", above);
  bubble.style.left = left + "px";
  bubble.style.top = (above ? anchor.top - bubble.offsetHeight - 8 : anchor.bottom + 8) + "px";
  bubble.style.setProperty("--tip", center - left + "px");
  bubble.style.visibility = "visible";
}, true);
// 滚动或调整窗口大小后，原坐标不再对应说明按钮。
dialog.addEventListener("scroll", (event) => {
  if (event.target.matches(".content")) dialog.querySelector(".bubble:popover-open")?.hidePopover();
}, true);
window.addEventListener("resize", () => dialog.querySelector(".bubble:popover-open")?.hidePopover());
function settings() {
  const a = draft.settings;
  popup(
    icon("settings-2") + "高级设置",
    field("name", "布局名称", draft.name, true) +
      '<section class="settings-group"><h3>窗口收起</h3>' +
      explained(check("toggle", "再次点击时收起", a.toggle), "再次点击时收起",
        "窗口都显示出来后，再点一次工作区按钮就能收起它们。") +
      explained(select("effect", "收起方式", ["最小化", "隐藏"], a.effect), "收起方式",
        "最小化后，点任务栏上的图标就能打开窗口。隐藏后，任务栏上也看不到这个窗口了，再点工作区按钮就能恢复。") +
      '</section><section class="settings-group"><h3>工作区互斥</h3>' +
      explained(check("exclusive", "启用工作区互斥", a.exclusive), "工作区互斥",
        "打开这个工作区时，同组的其他工作区会自动收起。两个工作区共用的窗口会留在桌面上。") +
      '<div class="exclusive options">' +
      explained(field("group", "互斥分组", a.group), "互斥分组",
        "组名相同的工作区属于同一组。比如“开发”和“设计”都填“工作”，打开“开发”时就会收起“设计”。") +
      '<datalist id="groups">' + [...new Set(["默认组", ...layouts.map((l) => l.settings.group)])]
        .map((g) => `<option value="${esc(g)}"></option>`).join("") + '</datalist>' +
      explained(select("strategy", "切换工作区时", ["跟随收起方式", "最小化", "隐藏"], a.strategy),
        "切换工作区时", "切到同组的其他工作区时，默认按上面选的方式收起当前窗口。也可以在这里单独选最小化或隐藏。") +
      '</div></section><section class="settings-group">' +
      explained(`<div role="radiogroup" aria-labelledby="restore-title" class="options">
        <h3 id="restore-title">窗口恢复方式</h3>
        <label class="checkline"><input type="radio" name="restore" value="keep" ${a.restore ? "" : "checked"}>保留上次的窗口位置和大小</label>
        <label class="checkline"><input type="radio" name="restore" value="apply" ${a.restore ? "checked" : ""}>按预设布局还原窗口位置和大小</label></div>`,
        "窗口恢复方式", "比如你把窗口拖到了右边。选“保留”后，下次恢复时它还在右边。选“按预设布局还原”后，它会回到你设置的位置和大小。") +
      "</section>",
    ({ name, ...data }) => edit(() => {
      draft.name = name.trim();
      draft.settings = { ...data, restore: data.restore === "apply", group: data.group.trim() || "默认组" };
    }),
  );
  dialog.querySelector('[name="group"]').setAttribute("list", "groups");
}
function detail(w, add = false) {
  const folder = w.type === 1;
  popup(
    folder ? "文件夹窗口" : "应用窗口",
    field("name", "名称", w.name, true) +
      field("path", folder ? "文件夹路径" : "程序路径", w.path, true) +
      (folder ? "" : field("args", "启动参数", w.args) + field("cwd", "工作目录", w.cwd)) +
      explained(select("reuse", "窗口复用策略", ["优先复用", "始终新建", "仅复用"], w.reuse),
        "窗口复用策略", "“优先复用”会先找已打开的窗口，找不到才新开。“始终新建”每次都尝试新开窗口。“仅复用”找不到就跳过。") +
      explained(check("sharing", "与其他工作区共享此窗口", w.share),
        "共享窗口", "比如两个工作区都要用同一个文件夹，给它们填上相同的共享名称，就能共用一个窗口。切换时，窗口会按各自的布局摆放。") +
      '<div class="sharing options">' + field("share", "共享名称", w.share, true) +
      '<small>在另一个工作区，给同一程序或文件夹填上相同的名称。</small></div>' +
      explained('<details><summary>高级窗口匹配</summary><div class="options">' +
        select("match", "标题匹配", ["包含", "完全匹配"], w.match) +
        field("title", "窗口标题", w.title) +
        field("cls", "窗口类名", w.cls) + "</div></details>", "高级窗口匹配",
        "同一个程序开了好几个窗口时，可以填入标题里的一段文字来区分它们。选“完全匹配”时，需要填完整标题。") +
      `<div class="row">${tile([[w.x / screens[w.m].w, w.y / screens[w.m].h, w.w / screens[w.m].w, w.h / screens[w.m].h]])}显示器 ${w.m + 1} · ${w.w} × ${w.h}</div>`,
    ({ sharing, share, ...data }) => edit(() => {
      if (add) draft.wins.push(w);
      Object.assign(w, data, { share: sharing ? share.trim() : "" });
      selection = [w.id];
    }),
    "确定并返回布局",
  );
  const { sharing, share } = dialog.querySelector("form").elements;
  share.disabled = !sharing.checked;
  sharing.onchange = () => { share.disabled = !sharing.checked; };
  share.oninvalid = () => share.setCustomValidity("请填写共享名称，或取消共享。");
  share.oninput = () => share.setCustomValidity("");
}
const nextId = () => Math.max(5, ...draft.wins.map((w) => w.id)) + 1;
function capture(mode) {
  const pick = mode === "pick",
    create = mode === "create";
  popup(
    pick ? "从运行窗口选择" : create ? "从桌面创建布局" : "从桌面添加",
    (create ? field("name", "布局名称", "新桌面布局", true) : "") +
      '<input type="search" aria-label="搜索窗口" placeholder="搜索窗口或程序"><div class="muted">模拟桌面 · 显示器 1</div>' +
      examples
        .map(
          (w) =>
            `<label class="checkline"><input type="${pick ? "radio" : "checkbox"}" name="win" value="${w.id}" ${pick ? "required" : create ? (w.id < 3 ? "checked" : "") : draft.wins.some((b) => b.path === w.path) ? "" : "checked"}>${logo(w)}<span class="label">${w.name}<small>${esc(w.path)}</small></span>${space}<small>${w.normal ? "最大化" : w.w + " × " + w.h}</small></label>`,
        )
        .join(""),
    (data) => {
      const list = Array.from(dialog.querySelectorAll(":checked"))
        .filter((el) => el.name === "win")
        .map((el) => structuredClone(examples[+el.value]));
      if (!list.length) {
        dialog.querySelector(".muted").textContent = "请至少选择一个窗口";
        return false;
      }
      if (pick) {
        detail({ ...list[0], id: nextId() }, true);
        return false;
      }
      if (create) {
        openLayout(layouts.length, { name: data.name.trim(), wins: list, settings: { ...defaults } });
      } else {
        edit(() => {
          selection = [];
          for (const w of list) {
            w.id = nextId();
            draft.wins.push(w);
            selection.push(w.id);
          }
        });
      }
    },
    pick ? "选择" : create ? "创建并预览" : "添加到布局",
  );
  dialog.querySelector('[type="search"]').oninput = (e) => {
    for (const row of dialog.querySelectorAll(".checkline"))
      row.hidden = !row.textContent.toLowerCase().includes(e.target.value.trim().toLowerCase());
  };
}
// 配置草稿与布局会话分离；只有外层保存才改变模拟运行入口。
function openLayout(id, source = layouts[id]) {
  index = id;
  draft = structuredClone(source);
  selection = draft.wins.length ? [draft.wins[0].id] : [];
  past = [];
  future = [];
  dialog.close();
  render();
}
function config() {
  popup(
    "配置编辑器",
    layouts.map((l, id) =>
      `<div class="row root-row"><span class="pill">${String(id + 1).padStart(2, "0")}</span>
      <span class="row">${icon("monitor")}桌面布局</span>
      <div class="label"><b>${esc(l.name)}</b><small>${l.wins.length} 个窗口</small></div>
      ${btn("open:" + id, "编辑布局", "pencil", "icon")}</div>`
    ).join("") +
    '<div class="row actions">' + btn("new", "新增根配置", "plus", "outline") +
      btn("create", "从桌面捕获", "monitor", "outline") + "</div>",
    () => {
      saved = structuredClone(layouts);
      openLayout(Math.min(index, layouts.length - 1));
      notice("配置已保存 · 仅保留在当前页面");
    }, "保存配置",
  );
  dialog.querySelector("footer [data-act=close]").dataset.act = "discard";
}
// 仅模拟当前页面保存的布局与另一方案的成员，不访问桌面。
const sessions = new Map([[0, "正在显示"], [-1, "已最小化"]]);
const other = { name: "美术环境", settings: { ...defaults, exclusive: true } };
function runtime() {
  const entries = [...saved.entries(), [-1, other]];
  popup(
    "运行中的桌面布局",
    '<div class="muted">模拟侧边栏 · 已保存的配置</div>' +
    entries.map(([id, l]) =>
      `<button class="outline" type="button" data-act="toggle:${id}">${icon("monitor")}<span class="elide">${esc(l.name)}</span>${space}<span class="pill">${sessions.get(id) || "未启动"}</span></button>`
    ).join("") +
    (saved[index] ? `<h3 class="elide">${esc(saved[index].name)} · ${saved[index].wins.length} 个窗口</h3>` +
      '<div class="pair">' +
      ["显示布局", "最小化布局", "隐藏布局", "重新应用布局", "更新为当前窗口布局", "重试失败窗口"]
        .map((s, i) => btn("run:" + i, s, "", "outline",
          i === 5 || (i > 0 && !sessions.has(index)) || (i === 3 && sessions.get(index) !== "正在显示")))
        .join("") + "</div>" + btn("close", "编辑桌面布局", "pencil", "outline") : "") +
      btn("run:6", "恢复所有隐藏窗口", "layers", "outline", ![...sessions.values()].includes("已隐藏")),
  );
}
function arrange() {
  const m = current()?.m || 0,
    group =
      selection.length > 1 ? chosen() : visible().filter((w) => w.m === m);
  if (!group.length || group.some((w) => w.m !== m || !frames[m]))
    return notice("请选择同一台已连接显示器上的窗口");
  popup(
    "布局模板",
    `<p>显示器 ${m + 1} · ${group.length} 个窗口</p><div class="pair">` +
      Object.entries(templates)
        .map(
          ([name, arr]) =>
            `<button type="button" class="template" data-act="apply:${name}" ${arr.length !== group.length ? "disabled" : ""}>${tile(arr)}${name}</button>`,
        )
        .join("") +
      "</div>" +
      (group.length > 4 ? "请选中 1 至 4 个窗口" : ""),
  );
}
function align(i) {
  const list = chosen(),
    s = screens[current().m],
    axis = i % 2 ? "y" : "x",
    size = i % 2 ? "h" : "w";
  list.sort((a, b) => a[axis] - b[axis]);
  let start = list[0][axis],
    end = Math.max(...list.map((w) => w[axis] + w[size])),
    gap =
      (end - start - list.reduce((n, w) => n + w[size], 0)) / (list.length - 1);
  if (i >= 4 && gap < 0) {
    start = 0;
    gap = (s[size] - list.reduce((n, w) => n + w[size], 0)) / (list.length - 1);
    if (gap < 0) return notice("空间不足，无法均匀分布");
  }
  edit(() => {
    for (const w of list) {
      w.normal = null;
      w[axis] = i < 2 ? start : i < 4 ? end - w[size] : Math.round(start);
      if (i >= 4) start += gap + w[size];
    }
  });
}
stage.oncontextmenu = (e) => {
  e.preventDefault();
  let el = e.target.closest(".win");
  if (!el) return;
  choose(+el.dataset.win);
  popup(
    "交换布局",
    visible()
      .filter((b) => b !== current())
      .map((b) => btn("swap:" + b.id, esc(b.name), "monitor", "outline"))
      .join("") || "没有其他可交换的窗口",
  );
};

document.onclick = (e) => {
  const button = e.target.closest("[data-act]"),
    row = e.target.closest(".item");
  if (!button) {
    if (row && e.target.tagName !== "INPUT")
      choose(+row.dataset.row, e.ctrlKey);
    return;
  }
  const [action, arg] = button.dataset.act.split(":"),
    i = +arg,
    w = current(),
    s = w && screens[w.m],
    b = draft.wins.find((w) => w.id === i);
  switch (action) {
    case "fold":
    case "expand": {
      const host = button.closest("dialog") || body;
      if (action === "fold") host.classList.toggle("collapsed");
      else {
        const wasCollapsed = host.classList.contains("collapsed");
        host.classList.remove("collapsed");
        host.classList.toggle("expanded", wasCollapsed || !host.classList.contains("expanded"));
      }
      button.closest(".caption-controls").outerHTML = captionControls(host);
      return;
    }
    case "theme":
      body.classList.toggle("dark");
      break;
    case "focus": {
      const hide =
        !body.classList.contains("hideList") ||
        !body.classList.contains("hideProps");
      body.classList.toggle("hideList", hide);
      body.classList.toggle("hideProps", hide);
      break;
    }
    case "props":
    case "list":
      body.classList.toggle(action === "list" ? "hideList" : "hideProps");
      if (innerWidth <= 900)
        body.classList.add(action === "list" ? "hideProps" : "hideList");
      break;
    case "snap":
      snap = !snap;
      break;
    case "dual":
      dual = !dual;
      zoom = 1;
      pan = [0, 0];
      break;
    case "minus":
    case "plus":
      zoom = clamp(zoom + (action === "minus" ? -0.1 : 0.1), 0.25, 4);
      break;
    case "fit":
      zoom = 1;
      pan = [0, 0];
      break;
    case "undo":
      if (past.length) {
        future.push(draft);
        draft = past.pop();
      }
      break;
    case "redo":
      if (future.length) {
        past.push(draft);
        draft = future.pop();
      }
      break;
    case "save":
      layouts[index] = structuredClone(draft);
      past = [];
      future = [];
      return config();
    case "cancel":
      body.classList.remove("collapsed");
      openLayout(Math.min(index, layouts.length - 1));
      return config();
    case "discard":
      layouts = structuredClone(saved);
      return openLayout(Math.min(index, layouts.length - 1));
    case "open":
      return openLayout(i);
    case "new":
      return popup("新增根配置", btn("blank", "桌面布局", "monitor", "outline"));
    case "blank":
      return openLayout(layouts.length, { name: "新桌面布局", wins: [], settings: { ...defaults } });
    case "close":
      return dialog.close();
    case "px":
    case "ratio":
      return edit(() => (w.ratio = action === "ratio"));
    case "pos":
      return edit(() => {
        w.normal = null;
        w.x = Math.round(((i % 3) * (s.w - w.w)) / 2);
        w.y = Math.round((Math.floor(i / 3) * (s.h - w.h)) / 2);
      });
    case "size":
      return edit(() => {
        w.normal = null;
        const key = i < 5 ? "w" : "h";
        w[key] = s[key] * [0.25, 1 / 3, 0.5, 2 / 3, 1][i % 5];
        limit(w);
      });
    case "settings":
      return settings();
    case "config":
      if (JSON.stringify(draft) !== JSON.stringify(layouts[index]))
        return popup("返回配置编辑器", "当前布局尚未确认。" +
          btn("save", "确认布局", "", "primary") + btn("cancel", "放弃本次修改", "", "outline"));
      return config();
    case "detail":
      return detail(b);
    case "copy":
      dialog.close();
      return edit(() => {
        const copy = { ...structuredClone(b), name: b.name + " 副本", id: nextId(), share: "" };
        if (copy.normal) geometry(copy, copy.normal);
        copy.normal = null;
        const screen = screens[copy.m];
        copy.x += copy.x + copy.w + 40 > screen.w ? -40 : 40;
        copy.y += copy.y + copy.h + 40 > screen.h ? -40 : 40;
        limit(copy);
        draft.wins.splice(draft.wins.indexOf(b) + 1, 0, copy);
        selection = [copy.id];
      });
    case "delete":
      dialog.close();
      return edit(() => draft.wins.splice(draft.wins.indexOf(b), 1));
    case "capture":
    case "pick":
    case "create":
      return capture(action);
    case "add":
      return popup(
        "添加窗口",
        btn("folder", "添加文件夹", "folder", "outline") +
          btn("app", "添加应用", "panels-top-left", "outline") +
          btn("pick", "从运行窗口选择", "monitor", "outline") +
          btn("picker", "准星拾取窗口", "search", "outline") +
          btn("capture", "从桌面批量添加", "layers", "outline"),
      );
    case "picker":
      return popup(
        "拾取模拟窗口",
        '<div class="picker">' +
          examples
            .map(
              (win) =>
                `<button type="button" data-act="picked:${win.id}">${logo(win)}${win.name}</button>`,
            )
            .join("") +
          "</div>",
      );
    case "picked":
      return detail({ ...examples[i], id: nextId() }, true);
    case "app":
    case "folder": {
      const m = dual && w ? w.m : 0, screen = screens[m];
      const offset = (draft.wins.filter((v) => v.m === m).length % 7) * 40;
      return detail({
        id: nextId(), name: "", path: "", type: action === "folder" ? 1 : 3,
        m, x: screen.w / 4 + offset, y: screen.h / 4 + offset,
        w: screen.w / 2, h: screen.h / 2, ratio: false, normal: null,
      }, true);
    }
    case "runtime":
      return runtime();
    case "run":
      if (i === 6) {
        for (const [id, state] of sessions)
          if (state === "已隐藏") sessions.set(id, "正在显示");
        return runtime();
      }
      if (i === 4) {
        edit(() => {
          for (const win of draft.wins) {
            const matches = examples.filter((a) => a.path === win.path);
            if (matches.length !== 1 || draft.wins.filter((a) => a.path === win.path).length !== 1) continue;
            const source = matches[0];
            geometry(win, box(source));
            win.normal = structuredClone(source.normal);
            win.m = source.m;
          }
        });
        dialog.close();
        return notice("已将可匹配的模拟窗口位置更新到草稿");
      }
      if (i === 3) {
        dialog.close();
        return notice("已模拟重新应用保存的布局");
      }
      if (i !== 0) {
        sessions.set(index, i === 1 ? "已最小化" : "已隐藏");
        return runtime();
      }
      // 显式显示与模拟点击共用互斥规则，但不会触发重复收起。
    case "toggle": {
      const id = action === "run" ? index : i;
      const a = (id === -1 ? other : saved[id]).settings;
      if (action === "toggle" && a.toggle && sessions.get(id) === "正在显示") {
        sessions.set(id, "已" + a.effect);
      } else {
        for (const [key, state] of sessions) {
          const previous = (key === -1 ? other : saved[key]).settings;
          if (key !== id && state === "正在显示" && a.exclusive && previous.exclusive && previous.group === a.group)
            sessions.set(key, "已" + (previous.strategy === "跟随收起方式" ? previous.effect : previous.strategy));
        }
        sessions.set(id, "正在显示");
      }
      return runtime();
    }
    case "templates":
      return arrange();
    case "apply":
      dialog.close();
      return edit(() => {
        const group =
            selection.length > 1
              ? chosen()
              : visible().filter((v) => v.m === (w?.m || 0)),
          f = screens[group[0].m];
        templates[arg].forEach(([x, y, width, height], index) => {
          let a = Math.round(f.w * x),
            b = Math.round(f.h * y);
          group[index].normal = null;
          geometry(group[index], [
            a,
            b,
            Math.round(f.w * (x + width)) - a,
            Math.round(f.h * (y + height)) - b,
          ]);
        });
      });
    case "align":
      if (chosen().some((v) => v.m !== w.m || !frames[v.m]))
        return notice("请选择同一台已连接显示器上的窗口");
      return popup(
        "对齐与分布",
        '<div class="pair">' +
          [
            "左对齐",
            "顶部对齐",
            "右对齐",
            "底部对齐",
            "水平均匀分布",
            "垂直均匀分布",
          ]
            .map((name, index) => btn("alignTo:" + index, name, "", "outline"))
            .join("") +
          "</div>",
      );
    case "alignTo":
      dialog.close();
      return align(i);
    case "swap":
      dialog.close();
      return edit(() => {
        const a = box(w);
        geometry(w, box(b));
        geometry(b, a);
        [w.m, b.m] = [b.m, w.m];
        [w.normal, b.normal] = [b.normal, w.normal];
      });
  }
  render();
};
document.onkeydown = (e) => {
  if (dialog.open || body.classList.contains("collapsed")) return;
  if (e.key === "Escape") return finish(true);
  if (e.target.matches("input,select")) {
    if (e.key === "Enter") e.target.blur();
    return;
  }
  if (drag) return;
  if (e.ctrlKey && ["z", "y"].includes(e.key)) {
    e.preventDefault();
    $('[data-act="' + (e.key === "z" ? "undo" : "redo") + '"]').click();
  }
  if (e.key.startsWith("Arrow") && selection.length) {
    e.preventDefault();
    edit(() => {
      for (const w of chosen()) {
        w.normal = null;
        w.x += Number(e.key === "ArrowRight") - Number(e.key === "ArrowLeft");
        w.y += Number(e.key === "ArrowDown") - Number(e.key === "ArrowUp");
        limit(w);
      }
    });
  }
};
if (innerWidth <= 900) body.classList.add("hideList", "hideProps");
new ResizeObserver(draw).observe(stage);
render();
