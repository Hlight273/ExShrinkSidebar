"use strict";
const main = document.querySelector("main");
const screens = [...main.querySelectorAll("section")];
const menu = document.querySelector("nav");
const dock = document.querySelector("#dock");
const ghost = document.querySelector("#ghost");
const output = document.querySelector("output");
// 停靠方向及模拟入口，仅使用仓库内的静态资源。
const edges = {top:"上方", bottom:"下方", left:"左侧", right:"右侧"};
const items = {terminal:"终端", folder:"工作目录", notepad:"记事本", combine:"工作流", default:"常用工具"};
// offset 为相对显示器起点的逻辑偏移，空值表示持续居中。
let current = {screen:0, edge:"left", offset:null};
let drag = null;

/** 将本地 Lucide 图标转换为菜单和工具栏共用的标记。 */
function icon(name, size = 18) {
  const paths = glyphs[name].map(([tag, attrs]) =>
    "<" + tag + " " + Object.entries(attrs).map(([k,v]) => k+'="'+v+'"').join(" ") + "/>");
  return '<svg aria-hidden="true" width="'+size+'" height="'+size+'" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">'+paths.join("")+"</svg>";
}

/** 同步按钮状态与双屏接缝，两块模拟屏分别按 100% 和 125% 缩放。 */
function configure(dual) {
  screens[1].hidden = !dual;
  document.querySelector("#single").setAttribute("aria-pressed", !dual);
  document.querySelector("#dual").setAttribute("aria-pressed", dual);
  screens.forEach((screen, n) => {
    screen.innerHTML = Object.keys(edges)
      .filter(edge => !dual || edge !== (n ? "left" : "right"))
      .map(edge => '<i class="'+edge+'" data-edge="'+edge+'"></i>').join("");
  });
  if (!dual) current.screen = 0;
  if (dual && current.edge === "right") current.screen = 1;
  finish();
}

/** 根据目标屏生成布局，预览和正式落点共享容量、缩放与限位规则。 */
function layout({screen, edge, offset}) {
  const rect = screens[screen].getBoundingClientRect();
  const vertical = edge === "left" || edge === "right";
  const span = vertical ? rect.height : rect.width;
  // 极小预览区也要容纳双端手柄和编辑入口。
  const scale = Math.min(screen ? 1.25 : 1, span * .9 / 136, (vertical ? rect.width : rect.height) / 88);
  const count = Math.max(0, Math.min(5, Math.floor((span * .9 / scale - 48) / 88) - 1));
  const length = (48 + 88 * (count + 1)) * scale;
  const mid = (span - length) / 2;
  const start = offset === null ? mid : Math.min(mid * 2, Math.max(0, offset * scale));
  const width = vertical ? 88 * scale : length;
  const height = vertical ? length : 88 * scale;
  const x = rect.left + (vertical ? edge === "right" ? rect.width - width : 0 : start);
  const y = rect.top + (vertical ? start : edge === "bottom" ? rect.height - height : 0);
  return {rect, vertical, scale, count, length, mid, start, width, height, x, y};
}

/** 只在容量改变时重建内容，避免指针移动时重复加载图标。 */
function paint(node, box) {
  const {vertical, scale, width, height, x, y, count} = box;
  if (node.dataset.count !== String(count)) {
    const grip = '<button class="grip" aria-label="调整停靠位置" aria-haspopup="true" title="拖动调整停靠位置，右键查看更多选项"></button>';
    const tiles = Object.entries(items).slice(0,count).map(([file,label]) =>
      '<div class="tile"><img draggable="false" alt="" src="../../src/ExShrinkSidebar/Resources/ButtonIcons/'+file+'.ico">'+label+'</div>');
    node.innerHTML = grip + tiles.join("") + '<div class="tile">'+icon("plus",40)+'编辑脚本</div>' + grip;
    node.dataset.count = count;
  }
  const area = main.getBoundingClientRect();
  node.classList.toggle("vertical", vertical);
  Object.assign(node.style, {width:width/scale+"px", height:height/scale+"px",
    transform:"translate("+(x-area.left)+"px,"+(y-area.top)+"px) scale("+scale+")", left:"0", top:"0"});
}

/** 取消时不改动当前位置；仅松手得到有效目标后传入新的落点。 */
function finish(next) {
  const previous = drag;
  drag = null;
  if (previous && dock.hasPointerCapture(previous.id)) dock.releasePointerCapture(previous.id);
  if (next) current = next;
  menu.hidden = ghost.hidden = true;
  main.classList.remove("dragging");
  screens.forEach(s => s.classList.remove("guides"));
  dock.style.opacity = "";
  paint(dock, layout(current));
  output.textContent = "显示器 "+(current.screen+1)+" · "+edges[current.edge]+(current.offset === null ? " · 居中" : "");
}

dock.onpointerdown = e => {
  if (!e.target.closest(".grip") || e.button !== 0 || drag) return;
  const box = layout(current);
  drag = {id:e.pointerId, x:e.clientX, y:e.clientY, dx:e.clientX-box.x, dy:e.clientY-box.y,
    target:current, active:false};
  dock.setPointerCapture(e.pointerId);
};

/** 通过不同的进入和退出距离稳定四角竞争、沿边吸附及居中磁吸。 */
function move(e) {
  if (!drag || e.pointerId !== drag.id) return;
  const x = e.clientX, y = e.clientY;
  if (!drag.active && Math.hypot(x-drag.x,y-drag.y) < 4) return;
  drag.active = true;
  main.classList.add("dragging");
  const screen = screens.findIndex(s => {
    const r = s.getBoundingClientRect();
    return !s.hidden && x>=r.left && x<r.right && y>=r.top && y<r.bottom;
  });
  screens.forEach((s,n) => s.classList.toggle("guides", n===screen));
  const old = drag.target?.screen === screen ? drag.target : null;
  drag.target = null;
  const origin = layout(current);
  let box = {...origin, x:x-drag.dx, y:y-drag.dy};
  if (screen >= 0) {
    const panel = screens[screen];
    const r = panel.getBoundingClientRect();
    const scale = screen ? 1.25 : 1;
    const d = {left:x-r.left, right:r.right-x, top:y-r.top, bottom:r.bottom-y};
    const available = [...panel.children].map(i=>i.dataset.edge);
    let edge = available.sort((a,b)=>d[a]-d[b])[0];
    if (old && d[old.edge]<=104*scale && d[old.edge]-d[edge]<=16*scale) edge = old.edge;
    if (d[edge] <= (edge===old?.edge ? 104 : 80)*scale) {
      const target = {screen, edge, offset:null};
      const centered = layout(target);
      // 同边保留抓取偏移，换边后用新布局的中心对齐指针。
      const same = screen===current.screen && edge===current.edge;
      const cursor = centered.vertical ? y-r.top : x-r.left;
      const start = cursor - (same ? centered.vertical ? drag.dy : drag.dx : centered.length/2);
      const threshold = old?.edge===edge && old.offset===null ? 20 : 12;
      if (Math.abs(start-centered.mid)>threshold*centered.scale) {
        target.offset = Math.max(0,Math.min(centered.mid*2,start))/centered.scale;
      }
      drag.target = target;
      box = layout(target);
    }
    for (const line of panel.children) {
      line.classList.toggle("hit",line.dataset.edge===drag.target?.edge);
      line.classList.toggle("center",drag.target?.offset===null);
    }
  }
  const rotate = !ghost.hidden && ghost.classList.contains("vertical")!==box.vertical;
  ghost.hidden = false;
  ghost.classList.toggle("snap",!!drag.target);
  paint(ghost,box);
  if (rotate && !matchMedia("(prefers-reduced-motion: reduce)").matches)
    ghost.animate([{opacity:.25},{}],100);
  const overlap = box.x<origin.x+origin.width && box.x+box.width>origin.x &&
    box.y<origin.y+origin.height && box.y+box.height>origin.y;
  dock.style.opacity = overlap ? "0" : ".25";
  output.textContent = drag.target ? "显示器 "+(screen+1)+" · "+edges[drag.target.edge]+
    (drag.target.offset===null ? " · 居中" : "") : "未吸附";
}
dock.onpointermove = move;
dock.onpointerup = e => {
  if (drag?.id !== e.pointerId) return;
  move(e);
  finish(drag.active ? drag.target : null);
};
dock.onlostpointercapture = dock.onpointercancel = () => { if (drag) finish(); };

let suppressMenu = false;
document.addEventListener("mousedown", e => {
  suppressMenu = !!drag && e.button === 2;
  if (suppressMenu) finish();
  if (!menu.contains(e.target)) menu.hidden = true;
}, true);
document.oncontextmenu = e => {
  e.preventDefault();
  if (drag || suppressMenu) {
    suppressMenu = false;
    finish();
    return;
  }
  if (e.target.closest("#dock .grip")) openMenu(e.clientX,e.clientY);
};

/** 手柄的键盘和鼠标入口共用菜单，接缝限制与吸附提示来自同一组可用边。 */
function openMenu(x,y) {
  const screen = current.screen;
  menu.replaceChildren();
  for (const [edge,label] of Object.entries(edges)) {
    const button = document.createElement("button");
    button.innerHTML = icon("panel-"+edge)+label+(edge===current.edge ? icon("check") : "");
    button.disabled = !screens[screen].querySelector("."+edge);
    if (button.disabled) button.title = "该边缘与其他显示器相连";
    button.onclick = () => finish({screen,edge,offset:null});
    menu.append(button);
  }
  if (!screens[1].hidden) {
    const other = 1-screen;
    const button = document.createElement("button");
    button.innerHTML = icon("monitor")+"移至显示器 "+(other+1);
    button.onclick = () => finish({screen:other,offset:null,
      edge:screens[other].querySelector("."+current.edge) ? current.edge : "top"});
    menu.append(button);
  }
  const center = document.createElement("button");
  center.innerHTML = icon("circle-dot")+"沿边居中";
  center.onclick = () => finish({...current,offset:null});
  menu.append(center);
  menu.hidden = false;
  menu.style.left = Math.min(x,innerWidth-menu.offsetWidth)+"px";
  menu.style.top = Math.min(y,innerHeight-menu.offsetHeight)+"px";
  menu.querySelector(":enabled").focus();
}
document.onkeydown = e => {
  if (e.key==="Escape") {
    if (!menu.hidden) dock.querySelector(".grip").focus();
    finish();
  } else if (!drag && e.target.closest("#dock .grip") &&
      (e.key==="Enter" || e.key===" " || e.key==="ContextMenu" || (e.shiftKey && e.key==="F10"))) {
    e.preventDefault();
    const rect = e.target.getBoundingClientRect();
    openMenu(rect.left,rect.bottom);
  }
};
window.onblur = window.onresize = () => finish();
for (const [id,name] of Object.entries({single:"monitor",dual:"columns-2",theme:"sun",reset:"rotate-ccw"})) {
  const button = document.getElementById(id);
  button.innerHTML = icon(name);
  button.setAttribute("aria-label",button.title);
  button.onclick = () => {
    if (id==="theme") button.innerHTML = icon(document.body.classList.toggle("light") ? "moon" : "sun");
    else if (id==="reset") finish({screen:0,edge:"left",offset:null});
    else configure(id==="dual");
  };
}
configure(false);
