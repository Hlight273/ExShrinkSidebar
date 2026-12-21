// 仅覆盖 Fluent 预览的呈现与表单，沿用四方案预览的会话、排序和保存逻辑。
window.fluentView = (() => {
  const palettes = JSON.parse(
    document.getElementById("palettes").textContent,
  ).themes;
  let palette = palettes[0];
  const labels = ["组合动作", "打开文件夹", "直接执行", "记事本"];
  const images = ["combine", "folder", "terminal", "notepad"].map(
    (k) => "../../src/ExShrinkSidebar/Resources/ButtonIcons/" + k + ".ico",
  );
  const image = (n) =>
    `<img width="32" height="32" alt="" src="${n ? images[n.type] : "../../src/ExShrinkSidebar/Resources/Icons/addConfig.png"}">`;
  function bar() {
    $("#compare").innerHTML =
      `<strong>${icon("panels-top-left")}ExShrinkSidebar</strong><nav>${["脚本配置编辑器", "管理方案", "停靠栏"].map((t, i) => cmd("page:" + i, pages[i][0], t, page === i ? "active" : "")).join("")}</nav><div class="tools">${palettes.map((t) => btn("palette:" + t.id, t.scheme === "dark" ? "moon" : "sun", t.name, "", true, 'aria-pressed="' + (t === palette) + '"')).join("")}${btn("reset", "rotate-ccw", "重置预览")}</div>`;
  }
  function apply(t) {
    palette = t;
    document.body.style.colorScheme = t.scheme;
    for (const [key, value] of Object.entries(palettes[0].colors))
      document.body.style.setProperty("--" + key, t.colors[key] || value);
    bar();
  }
  function info(n) {
    return [
      "步骤：" + n.children.length,
      "目录：" +
        (n.path || "未配置目录") +
        (n.place ? " · 角落：" + n.corner : ""),
      "执行：" + (n.path || "未配置执行目标") + (n.args ? " " + n.args : ""),
      "直接打开记事本",
    ][n.type];
  }
  function tree(rows, depth = 0) {
    return rows
      .map((n, i) => {
        const open = !n.type && !cur().closed.includes(n.id);
        return `<div class="branch">${depth ? "" : '<small class="root-label">根配置</small>'}<div class="node ${depth ? "child" : "root"} ${n.id === cur().selected ? "selected" : ""}" data-id="${n.id}" data-act="select:${n.id}">
 <div class="lead"><span class="grip" draggable="true" title="拖动排序">${icon("grip-vertical")}</span>${!n.type ? btn("toggle:" + n.id, open ? "chevron-down" : "chevron-right", "展开或折叠子节点", "twist") : ""}${image(n)}</div>
 <div class="fields"><button class="choice" type="button" data-act="type:${n.id}" aria-haspopup="listbox" aria-expanded="false" aria-label="功能：${labels[n.type]}" ${n.children.length ? 'disabled title="组合中仍有子节点"' : ""}><span>${labels[n.type]}</span>${icon("chevron-down")}</button>
 <input data-name aria-label="配置名称" placeholder="配置名称" value="${esc(n.name)}" title="${esc(n.name)}"><small class="num">第 ${i + 1} 项</small></div>
 <small class="summary" title="${esc(info(n))}">${esc(info(n))}</small>
 <div class="actions">${n.type === 0 ? btn("add:" + n.id, "plus", "添加子节点") : btn("edit:" + n.id, "sliders-horizontal", "编辑节点参数")}${btn("more:" + n.id, "ellipsis", "更多操作")}${btn("remove:" + n.id, "trash-2", "删除节点", "danger")}</div></div>
 ${open ? tree(n.children, depth + 1) : ""}</div>`;
      })
      .join("");
  }
  function dockView() {
    return `<div class="toolbar"><h2>停靠位置</h2><div class="grow"></div>${["top", "right", "bottom", "left"].map((k, i) => btn("edge:" + i, "panel-" + k, ["顶部", "右侧", "底部", "左侧"][i], i === edge ? "active" : "outline", true)).join("")}</div>
 <div class="desktop edge${edge}"><div class="dock">${[...cur().rows, null]
   .map((n) => {
     const name = n ? n.name : "编辑脚本";
     return `<button title="${esc(name)}" data-act="${n ? "peek:" + n.id : "page:0"}">${image(n)}<span>${esc(name.length > 8 ? name.slice(0, 8) + "…" : name)}</span></button>`;
   })
   .join(
     "",
   )}</div><div class="caption">${icon("monitor")}${esc(cur().name)}</div></div>`;
  }
  function status() {
    $("#status").innerHTML =
      icon(dirty ? "circle-alert" : "circle-check") +
      (dirty ? "有未保存的方案修改" : "已保存");
    const name = $(".picker button span");
    if (name) {
      name.parentElement.setAttribute("aria-haspopup", "listbox");
      name.parentElement.setAttribute("aria-expanded", "false");
    }
    if (name) name.textContent = cur().name + (cur().modified ? " *" : "");
  }
  function render() {
    bar();
    const p = cur();
    app.innerHTML = `<main><header class="title"><h1>${["脚本配置编辑器", "管理方案", "停靠栏"][page]}</h1><div class="grow"></div>${page === 0 ? btn("close", "x", "关闭编辑器") : cmd("page:0", "check", "完成")}</header>
 <div class="workspace">${
   page === 0
     ? `<div class="toolbar"><span>当前方案</span><div class="picker">${cmd("picker", "layers", p.name)}${icon("chevron-down")}</div>${current === active ? '<small class="live">使用中</small>' : ""}<div class="grow"></div>${cmd("page:1", "settings-2", "管理方案")}</div>
 <div class="tree">${tree(p.rows) || '<p class="empty">暂无根配置</p>'}</div>`
     : page === 1
       ? manager()
       : dockView()
 }</div>
 <footer><span id="status"></span><div class="grow"></div>${page === 0 ? cmd("add", "plus", "新增根配置") + cmd("finish", "save", "保存并关闭", "primary") : cmd("page:0", "pencil", "编辑脚本", "primary")}</footer></main>`;
    status();
    const list = $(".tree");
    if (list) {
      list.scrollTop = p.scroll;
      list.onscroll = () => (p.scroll = list.scrollTop);
    }
  }
  function details(n, parent) {
    if (!n) {
      const item = node(parent ? "新步骤" : "新配置", 2);
      (parent?.children || cur().rows).push(item);
      if (parent) cur().closed = cur().closed.filter((id) => id !== parent.id);
      cur().selected = item.id;
      touch();
      render();
      const input = $(".selected input");
      input.scrollIntoView({ block: "nearest" });
      input.select();
      return;
    }
    const dir = n.type === 1,
      exec = n.type === 2;
    const path = `<label>${dir ? "目录路径" : "执行目标"}<div class="line"><input name="path" value="${esc(n.path)}">${cmd("browse", "folder", "浏览")}</div></label><div class="choices" hidden></div>`;
    const placement = `<label class="line"><input name="place" type="checkbox" ${n.place ? "checked" : ""}>打开目录后调整到屏幕角落</label><fieldset ${n.place ? "" : "disabled"}><label>角落位置<input type="hidden" name="corner" value="${esc(n.corner)}"><button type="button" class="choice" data-act="corner" aria-expanded="false" aria-haspopup="listbox"><span>${esc(n.corner)}</span>${icon("chevron-down")}</button></label><div class="line">${["width", "height"].map((k, i) => `<label>${i ? "高" : "宽"}<input type="number" min="1" name="${k}" placeholder="屏幕的一半" value="${esc(n[k])}"></label>`).join("")}</div></fieldset>`;
    popup(
      esc(n.name) + " · 额外参数",
      (dir || exec ? path : "") +
        (dir
          ? placement
          : exec
            ? `<label>参数<input name="args" value="${esc(n.args)}"></label>`
            : "") +
        `<small class="hint">${dir ? "可配置打开的目录路径，并在目录窗口弹出后按屏幕四角和尺寸进行重定位。宽高留空时默认使用当前屏幕的一半。" : exec ? "Execute 会直接打开目标路径，并将参数字符串原样传给系统。适合 exe、bat、cmd、ps1 或其他已关联的文件。" : "当前动作类型没有额外参数。"}</small>`,
      ok(),
      () => {
        const form = modal.querySelector("form"),
          values = Object.fromEntries(new FormData(form));
        if (dir) values.place = !!values.place;
        if (dir || exec) {
          Object.assign(n, values);
          touch();
        }
        modal.close();
        render();
      },
    );
    if (dir)
      $("[name=place]").onchange = (e) =>
        ($("fieldset").disabled = !e.target.checked);
    if (dir || exec)
      $("[data-act=browse]").onclick = () => {
        const list = $(".choices");
        list.hidden = !list.hidden;
        list.innerHTML =
          "<small>模拟路径</small>" +
          [
            ...new Set(
              profiles
                .flatMap((p) => walk(p.rows))
                .filter((x) => x.type === n.type && x.path)
                .map((x) => x.path)
                .concat(dir ? "D:\\Workspace" : "notepad.exe"),
            ),
          ]
            .map((v) => cmd("choose", "folder", v, "plain"))
            .join("");
        list.onclick = (e) => {
          const b = e.target.closest("button");
          if (b) {
            $("[name=path]").value = b.title;
            list.hidden = true;
          }
        };
      };
  }
  // 三个入口只共享一个弹层。键盘移动焦点时不提交，确认后才更新草稿。
  let closeMenu;
  function openMenu(trigger, items, selected, choose, searchable = false) {
    const menu = document.createElement("div");
    menu.className = "choice-menu";
    menu.setAttribute("popover", "manual");
    menu.innerHTML =
      (searchable
        ? '<input aria-label="搜索方案" placeholder="搜索方案">'
        : "") +
      '<div role="listbox">' +
      items
        .map(
          (v, k) =>
            '<button type="button" role="option" tabindex="-1" aria-selected="' +
            (k === selected) +
            '" title="' +
            esc(v) +
            '"><span>' +
            esc(v) +
            "</span>" +
            (k === selected ? icon("check") : "") +
            "</button>",
        )
        .join("") +
      "</div><small hidden>没有匹配的方案</small>";
    (modal.open ? modal : document.body).append(menu);
    const options = [...menu.querySelectorAll("button")],
      filter = menu.querySelector("input");
    const bounds = trigger.getBoundingClientRect();
    menu.style.width =
      Math.min(
        innerWidth - 16,
        Math.max(bounds.width, searchable ? 230 : 150),
      ) + "px";
    menu.showPopover();
    menu.style.left =
      Math.max(8, Math.min(bounds.left, innerWidth - menu.offsetWidth - 8)) +
      "px";
    const below = innerHeight - bounds.bottom - 12,
      above = bounds.top - 12;
    const up = below < menu.offsetHeight && above > below;
    menu.style.maxHeight = Math.min(310, up ? above : below) + "px";
    menu.style.top =
      (up ? bounds.top - menu.offsetHeight - 4 : bounds.bottom + 4) + "px";
    trigger.setAttribute("aria-expanded", "true");
    function outside(e) {
      if (menu.contains(e.target)) return;
      if (e.type === "pointerdown" && trigger.contains(e.target)) return;
      closeMenu?.(false);
    }
    closeMenu = (restore = true) => {
      trigger.setAttribute("aria-expanded", "false");
      menu.remove();
      document.removeEventListener("pointerdown", outside, true);
      document.removeEventListener("scroll", outside, true);
      window.removeEventListener("resize", outside);
      closeMenu = null;
      if (restore) trigger.focus({ preventScroll: true });
    };
    document.addEventListener("pointerdown", outside, true);
    document.addEventListener("scroll", outside, true);
    window.addEventListener("resize", outside);
    options.forEach(
      (option, k) =>
        (option.onclick = () => {
          closeMenu();
          if (k !== selected) choose(k);
        }),
    );
    if (filter)
      filter.oninput = () => {
        options.forEach(
          (b) =>
            (b.hidden = !b.title
              .toLowerCase()
              .includes(filter.value.trim().toLowerCase())),
        );
        menu.querySelector("small").hidden = options.some((b) => !b.hidden);
      };
    menu.onkeydown = (e) => {
      if (e.isComposing) return;
      const available = options.filter((b) => !b.hidden);
      if (e.key === "Tab") {
        closeMenu();
        return;
      }
      if (e.key === "Escape") {
        e.preventDefault();
        closeMenu();
        return;
      }
      if (e.key === "Enter" && e.target === filter) {
        e.preventDefault();
        available[0]?.click();
        return;
      }
      const pos = available.indexOf(e.target);
      if (
        !["ArrowDown", "ArrowUp", "Home", "End"].includes(e.key) ||
        (!e.key.startsWith("Arrow") && pos < 0)
      )
        return;
      e.preventDefault();
      const last = available.length - 1;
      const next =
        e.key === "Home"
          ? 0
          : e.key === "End"
            ? last
            : e.key === "ArrowUp"
              ? pos <= 0
                ? last
                : pos - 1
              : pos === last
                ? 0
                : pos + 1;
      available[next]?.focus({ preventScroll: true });
      available[next]?.scrollIntoView({ block: "nearest" });
    };
    (filter || options[selected] || options[0]).focus({ preventScroll: true });
    options[selected]?.scrollIntoView({ block: "nearest" });
  }
  document.addEventListener("keydown", (e) => {
    if (
      ["ArrowDown", "ArrowUp"].includes(e.key) &&
      e.target.matches(".choice,[data-act=picker]")
    ) {
      e.preventDefault();
      e.target.click();
    }
  });
  function handle(a, i, n, control) {
    if (["picker", "type", "corner"].includes(a)) {
      if (closeMenu) {
        closeMenu();
        return true;
      }
      if (a === "picker")
        openMenu(
          control,
          profiles.map(
            (q) =>
              q.name +
              (q.modified ? " *" : "") +
              (q.id === active ? " · 使用中" : ""),
          ),
          profiles.indexOf(cur()),
          (k) => selectProfile(profiles[k].id),
          true,
        );
      if (a === "type")
        openMenu(control, labels, n.type, (k) => {
          n.type = k;
          n.path = n.args = "";
          n.place = false;
          cur().selected = n.id;
          touch();
          render();
          $('[data-act="type:' + n.id + '"]').focus({ preventScroll: true });
        });
      if (a === "corner") {
        const values = ["左上角", "右上角", "左下角", "右下角"],
          field = $("[name=corner]");
        openMenu(control, values, values.indexOf(field.value), (k) => {
          control.querySelector("span").textContent = field.value = values[k];
        });
      }
      return true;
    }
    if (a === "palette") apply(palettes.find((t) => t.id === i));
    else if (a === "finish") {
      page = 2;
      save();
    } else if (a === "close" && !dirty) {
      page = 2;
      render();
    } else if (a === "select" && control.matches(".node")) {
      cur().selected = n.id;
      $(".node.selected")?.classList.remove("selected");
      control.classList.add("selected");
    } else return false;
    return true;
  }
  document.addEventListener("input", (e) => {
    const field = e.target;
    if (!field.matches("[data-name]")) return;
    const n = find(field.closest(".node").dataset.id);
    touch();

    n.name = field.value;
    field.title = n.name;
    status();
  });
  // 初次绘制由共享预览脚本调用，切换颜色不重建编辑控件。
  return {
    bar,
    tree,
    details,
    handle,
    render() {
      if (!document.body.style.colorScheme) apply(palette);
      render();
    },
  };
})();
