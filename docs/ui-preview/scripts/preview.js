// 仅在当前页面内保存草稿和模拟快照，所有路径均为展示文本。
const $ = (s) => document.querySelector(s),
  modal = $("dialog"),
  app = $("#app");
const themes = {
  A: "Fluent Pro",
  B: "Precision Dark",
  C: "Studio Workspace",
  D: "Minimal Light",
};
const pages = [
  ["list-tree", "配置编辑器"],
  ["folder-kanban", "方案管理"],
  ["panel-top", "停靠栏"],
  ["blocks", "组件库"],
];
const types = [
  ["layers", "组合动作"],
  ["folder", "打开目录"],
  ["square-terminal", "执行程序"],
  ["notepad-text", "记事本"],
];
const esc = (v) =>
  String(v)
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll('"', "&quot;");
const view = window.fluentView;
const icon = (k) =>
  view
    ? fluentIcons[k]
    : '<svg aria-hidden="true" viewBox="0 0 24 24">' +
      glyphs[k]
        .map(
          ([tag, attrs]) =>
            "<" +
            tag +
            " " +
            Object.entries(attrs)
              .map(([k, v]) => k + '="' + v + '"')
              .join(" ") +
            "/>",
        )
        .join("") +
      "</svg>";
const btn = (a, g, label, cls = "", show = false, extra = "") =>
  `<button type="button" data-act="${a}" class="${cls} ${show ? "" : "ib"}" title="${esc(label)}" aria-label="${esc(label)}" ${extra}>${g ? icon(g) : ""}${show ? "<span>" + esc(label) + "</span>" : ""}</button>`;
const cmd = (a, g, t, c = "outline") => btn(a, g, t, c, true);
const tile = (n) =>
  `<span class="tile t${n.type}">${icon(types[n.type][0])}</span>`;
let seq = 0;
const node = (name, type, path = "", children = []) => ({
  id: ++seq,
  name,
  type,
  path,
  children,
  args: "",
  corner: "右上角",
  width: 960,
  height: 680,
  place: false,
});
const base = [
  node("开发环境", 0, "", [
    node("Visual Studio Code", 2, "Code.exe"),
    node("项目工作区", 1, "D:\\Workspace\\ExShrinkSidebar"),
    node("Windows Terminal", 2, "wt.exe"),
  ]),
  node("常用文件夹", 0, "", [
    node("下载", 1, "C:\\Users\\Demo\\Downloads"),
    node("文档", 1, "D:\\Documents"),
  ]),
  node("浏览器", 2, "msedge.exe"),
  node("快速笔记", 3),
  node("设计素材", 1, "D:\\Design\\Assets"),
  node("会议准备", 0, "", [
    node("会议记录", 3),
    node("共享资料", 1, "D:\\Team"),
  ]),
];
function profile(name, rows) {
  return {
    id: ++seq,
    name,
    rows,
    selected: rows[0]?.id,
    closed: rows.slice(1).map((n) => n.id),
    scroll: 0,
  };
}
const initial = [
  profile("日常工作", base),
  profile("专注开发", [
    node("打开解决方案", 2, "devenv.exe"),
    node("项目目录", 1, "D:\\Workspace"),
  ]),
  profile("设计协作", [
    node("设计源文件", 1, "D:\\Design"),
    node("灵感记录", 3),
  ]),
];
let profiles = structuredClone(initial),
  current = profiles[0].id,
  active = current,
  saved = structuredClone(profiles),
  dirty = false;
let theme = Object.hasOwn(themes, location.hash.slice(1))
    ? location.hash.slice(1)
    : "B",
  page = 0,
  query = "",
  edge = 0,
  timer,
  drag,
  edit;
const cur = () => profiles.find((p) => p.id === current);
const walk = (rows) => rows.flatMap((n) => [n, ...walk(n.children)]);
const find = (id) => walk(cur().rows).find((n) => n.id === +id);
function siblings(id, rows = cur().rows) {
  if (rows.some((n) => n.id === id)) return rows;
  for (const n of rows) {
    const list = siblings(id, n.children);
    if (list) return list;
  }
}
function toast(s) {
  $("#notice").textContent = s;
  clearTimeout(timer);
  timer = setTimeout(() => ($("#notice").textContent = ""), 2300);
}
function touch(p = cur()) {
  dirty = true;
  p.modified = true;
}
function selectProfile(id) {
  current = id;
  dirty =
    profiles.some((p) => p.modified) ||
    current !== active ||
    JSON.stringify(profiles.map((p) => p.id)) !==
      JSON.stringify(saved.map((p) => p.id));
  page = 0;
  query = "";
  render();
}
function search(value = "", hint = "搜索配置") {
  return `<label class="search">${icon("search")}<input type="search" aria-label="${hint}" placeholder="${hint}" value="${esc(value)}"></label>`;
}
function bar() {
  if (view) return view.bar();
  $("#compare").innerHTML =
    `<strong>${icon("swatch-book")}视觉方案</strong><div class="variants">${Object.entries(
      themes,
    )
      .map(
        ([k, v]) =>
          `<button data-act="theme:${k}" aria-pressed="${theme === k}" title="${v}"><b>${k}</b><span>${v}</span></button>`,
      )
      .join(
        "",
      )}</div><div class="tools">${btn("reset", "rotate-ccw", "重置模拟数据")}${btn("full", document.fullscreenElement ? "minimize" : "maximize", "切换全屏")}</div>`;
}
function navigation() {
  return `<aside><strong class="brand">${icon("panels-top-left")}ExShrinkSidebar</strong><nav>${pages.map(([g, t], i) => cmd("page:" + i, g, t, page === i ? "active" : "")).join("")}</nav>
 <div class="shortcuts"><div class="line"><small>我的方案</small>${btn("new", "plus", "新建方案")}</div>${profiles.map((p) => cmd("switch:" + p.id, p.id === active ? "circle-dot" : "layers", p.name + (p.modified ? " *" : ""), p.id === current ? "chosen" : "")).join("")}</div>
 <div class="local">${icon("monitor")}本地预览</div></aside>`;
}
function render() {
  if (view) return view.render();
  document.body.dataset.theme = theme;
  bar();
  app.innerHTML =
    navigation() +
    `<main><header class="title"><h1>${pages[page][1]}</h1>${page === 0 ? `<div class="picker">${cmd("picker", "layers", cur().name + (cur().modified ? " *" : ""))}${icon("chevrons-up-down")}</div>${active === current ? '<small class="live">使用中</small>' : ""}` : ""}<div class="grow"></div>${btn("close", "x", "关闭编辑器")}</header>
 <div class="workspace">${[editor, manager, dock, gallery][page]()}</div>
 <footer><span class="${dirty ? "changed" : ""}">${icon(dirty ? "circle-alert" : "circle-check")}${dirty ? "有未保存的更改" : "已保存"}</span><div class="grow"></div>${cmd("undo", "undo-2", "放弃更改", "plain").replace("<button", dirty ? "<button" : "<button disabled")}${cmd("save", "save", "保存配置", "primary")}</footer></main>`;
  if (!page) {
    $(".tree").scrollTop = cur().scroll;
    $(".tree").onscroll = (e) => (cur().scroll = e.target.scrollTop);
  }
}
function summary(n) {
  return n.type === 0
    ? n.children.length + " 个子动作"
    : n.type === 3
      ? "notepad.exe"
      : n.path || "未设置路径";
}
function tree(rows, depth = 0) {
  return rows
    .map((n, i) => {
      const group = n.type === 0,
        open = group && (!cur().closed.includes(n.id) || query),
        selected = cur().selected === n.id;
      if (
        query &&
        !walk([n]).some((x) =>
          (x.name + " " + summary(x))
            .toLowerCase()
            .includes(query.toLowerCase()),
        )
      )
        return "";
      return `<div class="branch"><div data-id="${n.id}" data-act="select:${n.id}" class="node ${selected ? "selected" : ""} ${depth ? "child" : "root"}" style="--level:${Math.min(depth, 4)}">
 <div class="name"><span draggable="true" title="同级排序" class="grip">${icon("grip-vertical")}</span>
 ${group ? btn("toggle:" + n.id, open ? "chevron-down" : "chevron-right", open ? "收起" : "展开", "twist") : '<span class="twist"></span>'}
 ${tile(n)}<div class="clip"><strong title="${esc(n.name)}">${esc(n.name)}</strong><small>${esc(summary(n))}</small></div><small class="ordinal">第 ${i + 1} 项</small></div>
 <span class="kind">${types[n.type][1]}</span><span class="path" title="${esc(summary(n))}">${esc(summary(n))}</span>
 <div class="actions">${group ? btn("add:" + n.id, "plus", "添加子动作") : ""}${btn("edit:" + n.id, "sliders-horizontal", "编辑参数")}${btn("more:" + n.id, "ellipsis", "更多操作")}</div></div>${open ? tree(n.children, depth + 1) : ""}</div>`;
    })
    .join("");
}
function editor() {
  const n = find(cur().selected);
  return `<div class="toolbar"><h2>动作列表</h2><small class="count">${cur().rows.length}</small><div class="grow"></div>${search(query)}${btn("fold", "chevrons-down-up", "展开或收起全部", "outline")}${cmd("add", "plus", "新增配置", "primary")}</div>
 <div class="split"><div class="list"><div class="columns"><span>名称</span><span>动作类型</span><span>目标 / 参数</span><span>操作</span></div><div class="tree">${tree(cur().rows) || empty()}</div></div>
 ${theme === "C" ? `<section class="inspector"><h2>${icon("settings-2")}节点属性</h2>${n ? `<div class="line">${tile(n)}<strong>${esc(n.name)}</strong></div><small>动作类型</small><p>${types[n.type][1]}</p><small>目标 / 参数</small><p>${esc(summary(n))}</p>${cmd("edit:" + n.id, "pencil", "编辑属性")}` : empty()}</section>` : ""}</div>`;
}
function empty() {
  return '<p class="empty">暂无匹配项</p>';
}
function manager() {
  return `<div class="toolbar"><h2>全部方案</h2><small class="count">${profiles.length}</small><div class="grow"></div>${search(query, "搜索方案")}${cmd("new", "plus", "新建方案", "primary")}</div><div class="scroll profiles">${profileRows()}</div>`;
}
function profileRows() {
  return (
    profiles
      .filter((p) => p.name.toLowerCase().includes(query.toLowerCase()))
      .map(
        (p) =>
          `<div class="profile line" data-pid="${p.id}"><span class="grip" draggable="true">${icon("grip-vertical")}</span>${cmd("switch:" + p.id, "layers", p.name + (p.modified ? " *" : ""), "plain")}${p.id === active ? '<small class="live">使用中</small>' : ""}${p.id === current ? "<small>编辑中</small>" : ""}<div class="grow"></div><small>${p.rows.length} 项</small>${btn("rename:" + p.id, "pencil", "重命名")}${btn("copy:" + p.id, "copy", "复制方案")}${btn("delete:" + p.id, "trash-2", "删除方案", "danger", false, profiles.length === 1 ? "disabled" : "")}</div>`,
      )
      .join("") || empty()
  );
}
function dock() {
  return `<div class="toolbar"><h2>停靠位置</h2><div class="grow"></div>${["top", "right", "bottom", "left"].map((g, i) => btn("edge:" + i, "panel-" + g, ["顶部", "右侧", "底部", "左侧"][i], i === edge ? "active" : "outline")).join("")}</div><div class="desktop edge${edge}"><div class="dock">${cur()
    .rows.map(
      (n) =>
        `<button data-act="peek:${n.id}" title="${esc(n.name)}" aria-label="${esc(n.name)}">${tile(n)}</button>`,
    )
    .join(
      "",
    )}${btn("add", "plus", "新增配置")}</div><div class="caption">${icon("monitor")}${esc(cur().name)}</div></div>`;
}
function gallery() {
  return `<div class="scroll samples"><h2>主题色板</h2><div class="line">${["bg", "panel", "line", "muted", "text", "accent", "error"].map((k) => `<div><i style="background:var(--${k})"></i><small>${k}</small></div>`).join("")}</div>
 <h2>文字层级</h2><div class="line"><h1>窗口标题</h1><strong>分组标题</strong><span>正文内容</span><small>辅助信息</small></div>
 <h2>动作与图标</h2><div class="line">${types.map(([g, t], type) => tile({ type }) + t).join("")}${["pencil", "copy", "trash-2", "sliders-horizontal", "grip-vertical"].map(icon).join("")}</div>
 <h2>按钮与交互</h2><div class="line">${cmd("add", "plus", "新增配置", "primary")}${cmd("close", "x", "关闭确认")}<button class="outline hover">悬停</button><button class="pressed">按下</button><button class="active">选中</button><button class="outline" disabled>禁用</button></div>
 <h2>输入与校验</h2><div class="line"><input value="普通输入"><input class="focus" value="键盘焦点"><input aria-invalid="true" value="方案名称已存在"><select aria-label="类型">${types.map((t) => "<option>" + t[1] + "</option>").join("")}</select></div>
 <h2>拖拽与落点</h2><div class="line"><div class="line dragging">${icon("grip-vertical")}${tile({ type: 1 })}项目工作区</div><div class="line target">${tile({ type: 0 })}开发环境</div></div></div>`;
}

function popup(title, body, actions = "", submit) {
  modal.innerHTML = `<form><div class="line"><h1>${title}</h1><div class="grow"></div>${btn("cancel", "x", "关闭")}</div>${body}<div class="error" role="alert"></div>${actions ? '<div class="buttons">' + cmd("cancel", null, "取消") + actions + "</div>" : ""}</form>`;
  modal.querySelector("form").onsubmit = (e) => {
    e.preventDefault();
    submit?.();
  };
  if (!modal.open) modal.showModal();
  const field = modal.querySelector("input");
  field?.focus();
  field?.select();
}
const ok = (text = "确定") =>
  `<button class="primary" type="submit">${icon("check")}${text}</button>`;
function confirmAction(title, message, cb, label = "确定") {
  popup(title, `<p>${esc(message)}</p>`, ok(label), () => {
    modal.close();
    cb();
    render();
  });
}
function naming(action, id) {
  const p = profiles.find((x) => x.id === id);
  const taken = (v) =>
    profiles.some(
      (x) =>
        (action !== "rename" || x !== p) &&
        x.name.toLowerCase() === v.toLowerCase(),
    );
  let name = p?.name || "新方案";
  if (action !== "rename") {
    let i = 1;
    do {
      let suffix = (p ? " - 副本" : "") + (i === 1 ? "" : " " + i);
      i++;
      name = (p?.name || "新方案").slice(0, 32 - suffix.length) + suffix;
    } while (taken(name));
  }
  popup(
    { new: "新建方案", copy: "复制方案", rename: "重命名方案" }[action],
    `<label>方案名称<input name="title" value="${esc(name)}"></label>`,
    ok(),
    () => {
      const v = modal.querySelector("[name=title]").value.trim();
      if (!v || v.length > 32 || taken(v))
        return ($(".error").textContent =
          "请输入 1 至 32 个字符，且不能与已有方案重名。");
      if (action === "rename") p.name = v;
      else {
        const rows = structuredClone(p?.rows || []);
        walk(rows).forEach((n) => (n.id = ++seq));
        const q = profile(v, rows);
        profiles.push(q);
        current = q.id;
      }
      touch(action === "rename" ? p : cur());
      query = "";
      modal.close();
      render();
    },
  );
}
function details(n, parent) {
  if (view) return view.details(n, parent);
  edit = structuredClone(n || node("", 2));
  const input = (key, title, type = "text") =>
    `<label>${title}<input name="${key}" type="${type}" ${type === "number" ? 'min="1" required' : ""} value="${esc(edit[key])}"></label>`;
  const params = () =>
    edit.type === 1
      ? input("path", "目录路径") +
        `<label class="line"><input name="place" type="checkbox" ${edit.place ? "checked" : ""}>指定资源管理器窗口位置</label><fieldset ${edit.place ? "" : "disabled"}><label>停靠角落<select name="corner">${["左上角", "右上角", "左下角", "右下角"].map((v) => `<option ${edit.corner === v ? "selected" : ""}>${v}</option>`).join("")}</select></label><div class="line">${input("width", "宽度", "number")}${input("height", "高度", "number")}</div></fieldset>`
      : edit.type === 2
        ? input("path", "程序路径") + input("args", "启动参数")
        : `<small>${edit.type === 0 ? "子动作按列表顺序执行" : "Windows 记事本"}</small>`;
  popup(
    n ? "节点详情" : parent ? "添加子动作" : "新增配置",
    input("name", "名称") +
      `<label>动作类型<select name="type" ${edit.children.length ? "disabled" : ""}>${types.map((t, i) => `<option value="${i}" ${i === edit.type ? "selected" : ""}>${t[1]}</option>`).join("")}</select></label><div class="params">${params()}</div>`,
    ok(),
    () => {
      edit.name = edit.name.trim();
      if (!edit.name || ([1, 2].includes(edit.type) && !edit.path.trim()))
        return ($(".error").textContent = "请填写名称和所需路径。");
      if (n) Object.assign(n, edit);
      else (parent?.children || cur().rows).push(edit);
      if (parent) cur().closed = cur().closed.filter((x) => x !== parent.id);
      cur().selected = edit.id;
      touch();
      query = "";
      modal.close();
      render();
      document
        .querySelector('[data-id="' + edit.id + '"]')
        ?.scrollIntoView({ block: "nearest" });
    },
  );
  modal.querySelector("form").oninput = (e) => {
    const f = e.target;
    edit[f.name] =
      f.type === "checkbox"
        ? f.checked
        : ["number", "select-one"].includes(f.type) && f.name !== "corner"
          ? +f.value
          : f.value;
    if (f.name === "type") $(".params").innerHTML = params();
    if (f.name === "place") $("fieldset").disabled = !f.checked;
  };
}
function save() {
  active = current;
  profiles.forEach((p) => (p.modified = false));
  saved = structuredClone(profiles);
  dirty = false;
  modal.close();
  render();
  toast("已保存到当前预览会话");
}
function discard() {
  profiles = structuredClone(saved);
  current = active;
  dirty = false;
  query = "";
  modal.close();
  render();
}
function more(n) {
  popup(
    "节点操作",
    `<div class="options">${cmd("edit:" + n.id, "pencil", "编辑参数", "plain")}${cmd("duplicate:" + n.id, "copy", "复制到当前列表", "plain")}${profiles
      .filter((p) => p !== cur())
      .map((p) =>
        cmd(
          "send:" + n.id + ":" + p.id,
          "arrow-right",
          "复制到 " + p.name,
          "plain",
        ),
      )
      .join(
        "",
      )}${cmd("remove:" + n.id, "trash-2", "删除节点", "danger")}</div>`,
  );
}
document.addEventListener("click", async (e) => {
  const control = e.target.closest("[data-act]");
  if (!control) return;
  const [a, i, j] = control.dataset.act.split(":"),
    id = +i,
    p = cur(),
    n = find(id);
  if (view?.handle(a, i, n, control)) return;
  switch (a) {
    case "theme":
      theme = i;
      location.hash = i;
      render();
      break;
    case "full":
      try {
        if (document.fullscreenElement) await document.exitFullscreen();
        else await document.documentElement.requestFullscreen();
      } catch {
        toast("当前窗口不支持全屏");
      }
      break;
    case "reset":
      confirmAction(
        "重置预览",
        "恢复初始模拟数据并清除本次编辑？",
        () => {
          profiles = structuredClone(initial);
          active = profiles[0].id;
          saved = structuredClone(profiles);
          page = edge = 0;
          discard();
        },
        "重置",
      );
      break;
    case "page":
      query = "";
      page = id;
      render();
      break;
    case "picker":
      popup(
        "切换方案",
        search("", "搜索方案") +
          '<div class="options">' +
          profiles
            .map((q) =>
              cmd(
                "switch:" + q.id,
                q.id === current ? "check" : "layers",
                q.name +
                  (q.modified ? " *" : "") +
                  (q.id === active ? " · 使用中" : ""),
                "plain",
              ),
            )
            .join("") +
          "</div>" +
          cmd("manage", "settings-2", "管理方案"),
      );
      break;
    case "manage":
      modal.close();
      query = "";
      page = 1;
      render();
      break;
    case "switch":
      modal.close();
      selectProfile(id);
      break;
    case "select":
      p.selected = id;
      $(".node.selected")?.classList.remove("selected");
      control.classList.add("selected");
      if (!view && theme === "C") render();
      break;
    case "fold": {
      const groups = walk(p.rows).filter((x) => !x.type);
      p.closed = groups.some((x) => !p.closed.includes(x.id))
        ? groups.map((x) => x.id)
        : [];
      query = "";
      render();
      break;
    }
    case "toggle":
      p.closed = p.closed.includes(id)
        ? p.closed.filter((x) => x !== id)
        : [...p.closed, id];
      query = "";
      render();
      break;
    case "add":
      details(null, n);
      break;
    case "edit":
      details(n);
      break;
    case "more":
      more(n);
      break;
    case "duplicate":
    case "send": {
      const copy = structuredClone(n),
        dest = j ? profiles.find((q) => q.id === +j) : p;
      walk([copy]).forEach((x) => (x.id = ++seq));
      (j ? dest.rows : siblings(id)).push(copy);
      touch(dest);
      modal.close();
      render();
      toast("已复制到 " + dest.name);
      break;
    }
    case "remove":
      confirmAction(
        "删除节点",
        "删除“" + n.name + "”及其全部子动作？",
        () => {
          let list = siblings(id);
          list.splice(list.indexOf(n), 1);
          if (!find(p.selected)) p.selected = p.rows[0]?.id;
          touch();
        },
        "删除",
      );
      break;
    case "new":
    case "rename":
    case "copy":
      naming(a, id);
      break;
    case "delete":
      if (profiles.length > 1)
        confirmAction(
          "删除方案",
          "删除“" + profiles.find((q) => q.id === id).name + "”及其配置？",
          () => {
            const idx = profiles.findIndex((q) => q.id === id);
            profiles.splice(idx, 1);
            if (current === id) current = (profiles[idx] || profiles.at(-1)).id;
            dirty = true;
          },
          "删除",
        );
      break;
    case "edge":
      edge = id;
      render();
      break;
    case "peek":
      toast(n.name + " · " + summary(n));
      break;
    case "save":
      save();
      break;
    case "cancel":
      modal.close();
      break;
    case "undo":
      confirmAction("放弃更改", "恢复上次保存的全部方案？", discard, "放弃");
      break;
    case "close":
      popup(
        "关闭编辑器",
        "<p>是否保存当前配置并返回停靠栏？</p>",
        cmd("leave", null, "不保存") + ok("保存"),
        () => {
          page = 2;
          save();
        },
      );
      break;
    case "leave":
      page = 2;
      discard();
      break;
  }
});
window.onhashchange = () => {
  const k = location.hash.slice(1) || "B";
  if (Object.hasOwn(themes, k) && theme !== k) {
    theme = k;
    render();
  }
};
document.addEventListener("fullscreenchange", bar);
document.addEventListener("input", (e) => {
  if (e.target.type !== "search") return;
  const v = e.target.value.trim();
  if (modal.open) {
    modal
      .querySelectorAll(".options button")
      .forEach(
        (b) =>
          (b.hidden = !b.textContent.toLowerCase().includes(v.toLowerCase())),
      );
    return;
  }
  query = v;
  if (page === 0)
    $(".tree").innerHTML =
      (view ? view.tree(cur().rows) : tree(cur().rows)) || empty();
  else if (page === 1) $(".profiles").innerHTML = profileRows();
});
app.oncontextmenu = (e) => {
  let row = e.target.closest(".node");
  if (row) {
    e.preventDefault();
    more(find(row.dataset.id));
  }
};
app.ondblclick = (e) => {
  if (view) return;
  const row = e.target.closest(".node");
  if (row && !e.target.closest("button")) details(find(row.dataset.id));
};
// 用节点标识查回完整同级列表，不按筛选后的行号排序。
const holder = (e) => e.target.closest("[data-id],[data-pid]");
app.ondragstart = (e) => {
  const row = holder(e);
  if (!row) return;
  const id = +(row.dataset.id || row.dataset.pid);
  drag = { id, list: row.dataset.pid ? profiles : siblings(id) };
  e.dataTransfer.setData("text/plain", String(id));
  e.dataTransfer.setDragImage(row, 12, 12);
  row.classList.add("dragging");
};
app.ondragover = (e) => {
  const row = holder(e),
    id = +(row?.dataset.id || row?.dataset.pid);
  $(".tree .target,.profiles .target")?.classList.remove("target");
  if (drag && id !== drag.id && drag.list.some((x) => x.id === id)) {
    e.preventDefault();
    row.classList.add("target");
  }
};
app.ondrop = (e) => {
  e.preventDefault();
  const row = holder(e);
  if (!drag || !row?.classList.contains("target")) return;
  const { id, list } = drag;
  const to = list.findIndex(
    (x) => x.id === +(row.dataset.id || row.dataset.pid),
  );
  list.splice(
    to,
    0,
    ...list.splice(
      list.findIndex((x) => x.id === id),
      1,
    ),
  );
  if (list === profiles) dirty = true;
  else touch();
  drag = null;
  render();
};
app.ondragend = () => {
  drag = null;
  app
    .querySelectorAll(".node,.profile")
    .forEach((r) => r.classList.remove("dragging", "target"));
};
render();
