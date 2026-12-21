// 预览会话仅保留在本页内存中，不读取用户配置或启动任何动作。
(() => {
  const $ = selector => document.querySelector(selector);
  const tree = $("#tree"), profile = $("#profile");
  const types = ["组合动作","打开文件夹","直接执行","记事本"];
  const files = ["combine","folder","terminal","notepad"];
  const examples = [
    {name:"日常工作", items:[
      {name:"启动工作环境",type:0,children:[
        {name:"项目文档",type:1,path:"D:/Workspace/Docs"},
        {name:"开发工具",type:0,children:[
          {name:"代码编辑器",type:2,path:"Code.exe"},
          {name:"本地终端",type:2}
        ]},
        {name:"随手记录",type:3}
      ]},
      {name:"下载目录",type:1,path:"D:/Downloads"},
      {name:"截图工具",type:2},
      {name:"整理设计素材",type:0,closed:true,children:[
        {name:"素材库",type:1,path:"D:/Design"},{name:"整理清单",type:3}
      ]},
      {name:"会议记录",type:3},
      {name:"项目归档与历史版本备份目录（仅供预览的长名称示例）",type:1,path:"D:/Archive"},
      {name:"浏览器",type:2,path:"browser.exe"},
      {name:"临时文件",type:1},
      {name:"周报",type:3},
      {name:"常用脚本",type:0,children:[{name:"打包",type:2,path:"build.cmd"}]}
    ]},
    {name:"个人",items:[{name:"照片",type:1,path:"D:/Pictures"},{name:"读书笔记",type:3}]}
  ];
  const icon = key => '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">'+
    glyphs[key].map(([tag,attrs])=>'<'+tag+' '+Object.entries(attrs).map(([k,v])=>k+'="'+v+'"').join(' ')+'/>').join('')+'</svg>';
  const typeImage = i => '<img alt="" src="../../src/ExShrinkSidebar/Resources/ButtonIcons/'+files[i]+'.ico">';
  const typeHtml = i => typeImage(i)+typeName(i);
  const button = (key,label,cls="") => '<button type="button" class="icon '+cls+'" title="'+label+'" aria-label="'+label+'">'+icon(key)+'</button>';
  const typeName=i=>en?["Combined action","Open folder","Execute","Notepad"][i]:types[i];
  let en=false, menu, current, profiles, snapshot;
  const t=(zh,english)=>en?english:zh;
  const main=$("main"), notice=$("output");
  const escape=value=>String(value).replaceAll("&","&amp;").replaceAll("<","&lt;").replaceAll('"',"&quot;");
  const positions=new WeakMap(), selections=new WeakMap();
  const key="ExShrinkSidebar.compact.preview.v1";
  // 仅保存模拟快照；折叠和选中属于视图，不参与草稿比较。
  const serialize=value=>JSON.stringify(value,(k,v)=>k==="closed"?undefined:v);
  const state=()=>({profiles,active:current.id});
  const dirty=()=>serialize(state())!==serialize(snapshot);
  const caption=p=>p.name+(serialize(p)!==serialize(snapshot.profiles.find(x=>x.id===p.id))?" *":"");
  function refresh(){
    profile.innerHTML='<span>'+escape(caption(current))+'</span>'+icon("chevron-down");
    profile.title=current.name;
    notice.textContent=dirty()?t("未保存","Unsaved"):"";
  }
  function save(){
    try{
      const data=serialize(state());
      sessionStorage.setItem(key,data);
      snapshot=JSON.parse(data);
      refresh();notice.textContent=t("已保存到预览会话","Saved in preview");
      return true;
    }catch{
      notice.textContent=t("浏览器未允许保存，草稿已保留","Storage unavailable; draft retained");
      return false;
    }
  }
  function switchTo(p){
    positions.set(current,[tree.scrollLeft,tree.scrollTop]);
    current=p;render();tree.scrollTo(...(positions.get(p)||[0,0]));
  }
  // 普通选项、搜索列表与右键菜单共用弹层；仅确认时修改选中值。
  function dismiss(){
    if(!menu)return;
    menu.anchor.setAttribute("aria-expanded","false");
    menu.remove();menu=null;
  }
  function popup(anchor,options,choose,search=false,point=null){
    if(menu?.anchor===anchor){dismiss();return;}
    dismiss();
    const box=document.createElement("div");
    menu=box;box.anchor=anchor;box.className="popup";
    anchor.setAttribute("aria-expanded","true");
    (anchor.closest("dialog")||document.body).append(box);
    const r=anchor.getBoundingClientRect();
    box.style.width=Math.min(innerWidth-16,point?235:Math.max(r.width,195))+"px";
    const filter=document.createElement("input"), list=document.createElement("div");
    filter.placeholder=t("搜索方案","Search profiles");
    if(search)box.append(filter);
    if(point){
      const label=document.createElement("strong");
      label.textContent=t("复制到其他方案","Copy to profile");box.append(label);
    }
    box.append(list);list.className="options";
    let cursor=-1;
    function fill(){
      list.replaceChildren();
      for(const option of options){
        if(!option.name.toLowerCase().includes(filter.value.trim().toLowerCase()))continue;
        const b=document.createElement("button");
        b.type="button";b.className=option.selected?"selected":"";
        b.innerHTML=(option.image||"")+"<span>"+escape(option.name)+"</span>"+(option.active?"<small>"+t("使用中","In use")+"</small>":"")+(option.selected?icon("check"):"");
        b.title=option.name;b.onclick=()=>{dismiss();anchor.focus({preventScroll:true});choose(option.value);};
        list.append(b);
      }
      cursor=-1;
      if(!list.children.length)list.textContent=t("没有可选方案","No matching profiles");
    }
    filter.oninput=fill;fill();
    const x=point?.clientX??r.left,y=point?.clientY??r.bottom+4;
    box.style.left=Math.max(8,Math.min(x,innerWidth-box.offsetWidth-8))+"px";
    box.style.top=Math.max(6,y+box.offsetHeight>innerHeight?(point?.clientY??r.top)-box.offsetHeight-4:y)+"px";
    box.onkeydown=e=>{
      if(e.isComposing)return;
      const buttons=[...list.children];
      if(e.key==="Tab"){dismiss();return;}
      if(!buttons.length){if(e.key==="Enter")e.preventDefault();return;}
      if(["ArrowDown","ArrowUp"].includes(e.key)){
        e.preventDefault();
        if(cursor<0)cursor=e.key==="ArrowDown"?0:buttons.length-1;
        else cursor=(cursor+(e.key==="ArrowDown"?1:-1)+buttons.length)%buttons.length;
        buttons.forEach((b,i)=>b.classList.toggle("cursor",i===cursor));
        buttons[cursor].scrollIntoView({block:"nearest"});
      }else if(e.key==="Enter"){
        e.preventDefault();buttons[cursor<0?Math.max(0,buttons.indexOf(document.activeElement)):cursor].click();
      }
    };
    (search?filter:list.querySelector(".selected")||list.firstElementChild)?.focus({preventScroll:true});
    list.querySelector(".selected")?.scrollIntoView({block:"nearest"});
  }
  profile.onclick=()=>popup(profile,profiles.map(p=>({value:p,name:caption(p),active:p.id===snapshot.active,selected:p===current})),switchTo,true);
  document.addEventListener("pointerdown",e=>{
    if(menu&&!menu.contains(e.target)&&!menu.anchor.contains(e.target))dismiss();
  },true);
  document.addEventListener("keydown",e=>{
    if(e.key==="Escape"&&menu){e.preventDefault();e.stopImmediatePropagation();menu.anchor.focus();dismiss();}
  },true);
  tree.onscroll=dismiss;
  window.onresize=()=>{
    dismiss();
    for(const win of document.querySelectorAll("main,dialog"))win.removeAttribute("style");
  };
  // 对话框堆叠用于二次确认和模拟浏览，关闭上层时保留下层输入。
  function modal(title,content,actions){
    dismiss();
    const d=document.createElement("dialog");
    d.innerHTML='<form><header><h2>'+escape(title)+'</h2>'+button("x",t("关闭","Close"),"exit")+'</header><div class="fields">'+content+'</div><div class="error" role="alert"></div><footer>'+actions+'</footer></form>';
    document.body.append(d);
    d.querySelector(".exit").onclick=()=>d.close();
    d.querySelector("form").onsubmit=e=>e.preventDefault();
    d.onclose=()=>{if(d.contains(menu))dismiss();d.remove();};
    d.showModal();
    return d;
  }
  const actions=()=>'<button type="button" class="back">'+t("取消","Cancel")+'</button><button class="primary">'+t("确定","OK")+'</button>';
  function edit(node){
    const folder=node.type===1;
    const corners=en?["Top left","Top right","Bottom left","Bottom right"]:["左上角","右上角","左下角","右下角"];
    let corner=node.corner??0;
    const d=modal(node.name+" · "+t("更多参数","Parameters"),
      '<label>'+ (folder?t("目录路径","Folder"):t("执行目标","Target"))+'</label><div class="line"><input name="path"><button type="button" class="browse">'+t("浏览","Browse")+'</button></div>'+
      (folder?'<label class="line"><input type="checkbox" name="place">'+t("打开后调整到屏幕角落","Position window after opening")+'</label><div class="placement"><button type="button" class="corner"></button>'+t("宽","W")+'<input name="w" type="number" min="1" max="2147483647">'+t("高","H")+'<input name="h" type="number" min="1" max="2147483647"></div><small>'+t("宽高留空时使用当前屏幕的一半。","Blank dimensions use half the screen.")+'</small>':'<label>'+t("启动参数","Arguments")+'</label><input name="args">'),actions());
    const f=d.querySelector("form"),a=f.elements;
    a.path.value=node.path||"";
    if(folder){
      const c=d.querySelector(".corner");
      const update=()=>{c.innerHTML=corners[corner]+icon("chevron-down");d.querySelector(".placement").hidden=!a.place.checked; a.w.disabled=a.h.disabled=!a.place.checked;};
      a.place.checked=node.corner!=null;a.w.value=node.w||"";a.h.value=node.h||"";
      a.place.onchange=update;update();
      c.onclick=()=>popup(c,corners.map((name,i)=>({name,value:i,selected:i===corner})),i=>{corner=i;update();});
    }else a.args.value=node.args||"";
    d.querySelector(".browse").onclick=()=>{
      const paths=folder?["D:/Workspace","D:/Downloads","D:/Documents"]:["C:/Windows/notepad.exe","D:/Tools/Code.exe","D:/Scripts/build.cmd"];
      const picker=modal(t("模拟浏览","Sample paths"),paths.map(x=>'<button type="button">'+icon(folder?"folder":"terminal")+x+'</button>').join(""),"");
      picker.querySelectorAll(".fields button").forEach((b,i)=>b.onclick=()=>{a.path.value=paths[i];picker.close();});
    };
    d.querySelector(".back").onclick=()=>d.close();
    f.onsubmit=e=>{
      e.preventDefault();node.path=a.path.value.trim();
      if(!folder)node.args=a.args.value.trim();
      if(folder&&a.place.checked)Object.assign(node,{corner,w:a.w.value,h:a.h.value});
      else {delete node.corner;delete node.w;delete node.h;}
      d.close();render();
    };
  }
  // 以同级完整容器的中线为界；指针停住时也要继续边缘滚动。
  function sortable(handle,box,list,item,viewport,commit){
    handle.onpointerdown=e=>{
      if(e.button!==0)return;
      e.preventDefault();handle.setPointerCapture(e.pointerId);
      const row=handle.parentElement,r=row.getBoundingClientRect();
      let ghost,target,after,frame,point=e;
      function update(){
        const {clientX:x,clientY:y}=point,b=viewport.getBoundingClientRect();
        const inside=x>=b.left&&x<=b.right&&y>=b.top&&y<=b.bottom;
        ghost.hidden=!inside;ghost.style.left=x-e.clientX+r.left+"px";ghost.style.top=y-e.clientY+r.top+"px";
        target?.classList.remove("over");target=null;
        if(!inside)return;
        const speed=Math.max(0,38-(b.bottom-y))-Math.max(0,38-(y-b.top));
        viewport.scrollTop+=speed/3;
        for(const sibling of box.parentElement.children){
          if(sibling===box||!sibling.model)continue;
          const rect=sibling.getBoundingClientRect();
          if(y<rect.top||y>rect.bottom||x<rect.left||x>rect.right)continue;
          target=sibling;after=y>=(rect.top+rect.bottom)/2;
          target.classList.add("over");break;
        }
      }

      function tick(){update();frame=requestAnimationFrame(tick);}
      handle.onpointermove=m=>{
        point=m;
        if(ghost||Math.hypot(m.clientX-e.clientX,m.clientY-e.clientY)<5)return;
        ghost=row.cloneNode(true);ghost.classList.add("ghost");ghost.style.width=r.width+"px";
        (box.closest("dialog")||document.body).append(ghost);box.style.opacity="0";tick();
      };
      function finish(up){
        if(ghost&&up){point=up;update();}
        cancelAnimationFrame(frame);ghost?.remove();box.style.opacity="";target?.classList.remove("over");
        handle.onpointermove=handle.onpointerup=handle.onlostpointercapture=null;
        document.removeEventListener("keydown",stop,true);
        if(handle.hasPointerCapture(e.pointerId))handle.releasePointerCapture(e.pointerId);
        if(!up||!target)return;
        const from=list.indexOf(item);list.splice(from,1);
        const to=list.indexOf(target.model)+Number(after);list.splice(to,0,item);
        if(from!==to)commit();
      }
      function stop(k){if(k.key==="Escape"){k.preventDefault();finish();}}
      document.addEventListener("keydown",stop,true);
      handle.onpointerup=finish;handle.onlostpointercapture=()=>finish();
    };
  }
  $("#manage").onclick=()=>{
    const d=modal(t("管理方案","Manage profiles"),'<div class="line"><input type="search"><button class="primary create" type="button">'+icon("plus")+t("新方案","New profile")+'</button></div><div class="profiles"></div>','<button type="button" class="done">'+t("完成","Done")+'</button>');
    const search=d.querySelector("input"),list=d.querySelector(".profiles"),add=d.querySelector(".create"),error=d.querySelector(".error");
    search.placeholder=t("搜索方案","Search profiles");
    let pending;
    function start(source,copy){
      pending=source;
      if(!source||copy){
        search.value="";
        const base=copy?source.name+t(" 副本"," copy"):t("新方案","New profile");
        let name=base,i=2;
        while(profiles.some(p=>p.name.toLowerCase()===name.toLowerCase()))name=base+" "+i++;
        pending={name,id:crypto.randomUUID(),items:copy?structuredClone(source.items):[]};
      }
      draw();
    }
    function draw(){
      error.textContent="";list.replaceChildren();
      search.disabled=add.disabled=!!pending;
      const visible=profiles.filter(p=>p.name.toLowerCase().includes(search.value.trim().toLowerCase()));
      if(pending&&!profiles.includes(pending))visible.push(pending);
      for(const p of visible){
        const line=document.createElement("div");line.className="line profileRow"+(p===current?" selected":"");line.model=p;list.append(line);
        if(p===pending){
          line.innerHTML='<input>'+button("check",t("确定","OK"),"accept")+button("x",t("取消","Cancel"),"reject");
          const input=line.querySelector("input");input.value=p.name;input.select();input.focus();line.scrollIntoView({block:"nearest"});
          line.querySelector(".accept").onclick=()=>{
            const name=input.value.trim();
            if(!name||profiles.some(q=>q!==p&&q.name.toLowerCase()===name.toLowerCase())){
              error.textContent=t("请输入非空且不重复的方案名称","Enter a unique, nonempty name");input.focus();return;
            }
            p.name=name;
            if(!profiles.includes(p)){profiles.push(p);switchTo(p);}
            pending=null;draw();refresh();
          };
          line.querySelector(".reject").onclick=()=>{pending=null;draw();};
          input.onkeydown=e=>{if(!e.isComposing&&e.key==="Enter"){e.preventDefault();line.querySelector(".accept").click();}};
          continue;
        }
        line.innerHTML=button("grip-vertical",t("排序","Reorder"),"grip")+"<span>"+escape(p.name)+"</span>"+
          (p.id===snapshot.active?"<small>"+t("使用中","In use")+"</small>":"")+button("pencil",t("重命名","Rename"),"rename")+button("copy",t("复制","Duplicate"),"copy")+button("trash-2",t("删除","Delete"),"remove");
        if(pending){line.querySelectorAll("button").forEach(b=>b.disabled=true);continue;}
        sortable(line.querySelector(".grip"),line,profiles,p,list,()=>{draw();refresh();});
        line.querySelector(".rename").onclick=()=>start(p,false);
        line.querySelector(".copy").onclick=()=>start(p,true);
        const remove=line.querySelector(".remove");remove.disabled=profiles.length===1;
        remove.onclick=()=>{
          const confirm=modal(t("删除方案","Delete profile"),escape(p.name)+"?",actions());
          confirm.querySelector(".back").onclick=()=>confirm.close();
          confirm.querySelector("form").onsubmit=e=>{
            e.preventDefault();const i=profiles.indexOf(p);profiles.splice(i,1);
            if(current===p)switchTo(profiles[Math.min(i,profiles.length-1)]);
            confirm.close();draw();refresh();
          };
        };
      }
      if(!visible.length)list.textContent=t("没有匹配的方案","No matching profiles");
    }
    search.oninput=draw;add.onclick=()=>start();draw();
    d.oncancel=e=>{if(pending){e.preventDefault();pending=null;draw();}};
    d.querySelector(".done").onclick=d.querySelector(".exit").onclick=()=>{
      if(pending){error.textContent=t("请先确认或取消命名","Finish editing the name first");return;}
      d.close();
    };
  };
  // 层级路径按当前同级顺序重算，根编号补零只影响展示。
  function render(focusNode) {
    tree.replaceChildren();
    refresh();
    function draw(list,parent,prefix) {
      list.forEach((node,index)=>{
        const path=prefix+(index+1), group=node.type===0;
        const nested=!!prefix, box=document.createElement(nested?"div":"article");
        const row=document.createElement("div");
        parent.append(box);
        box.append(row);
        row.className="row";
        const needsPath=node.type===1||node.type===2;
        const tag=group?'<span class="tag">'+node.children.length+t(" 步"," steps")+"</span>":
          needsPath&&!node.path?'<span class="tag warn">'+t("未配置","Not set")+'</span>':'';
        row.innerHTML=button("grip-vertical",t("同级排序","Reorder"),"grip")+
          '<span class="number">'+(nested?path:path.padStart(2,"0"))+'</span>'+
          (group?button(node.closed?"chevron-right":"chevron-down",node.closed?t("展开","Expand"):t("折叠","Collapse"),"toggle"):'<span class="space"></span>')+
          '<button class="type" aria-haspopup="true">'+typeHtml(node.type)+icon("chevron-down")+'</button>'+
          '<div class="name"><input aria-label="动作名称">'+tag+'</div>'+
          (group?button("plus",t("添加子动作","Add child"),"child"):needsPath?button("settings-2",t("更多参数","Parameters"),"params"):"")+
          button("trash-2",t("删除","Delete"),"remove");
        const input=row.querySelector("input");
        input.value=node.name;input.setAttribute("aria-label",t("动作名称","Action name"));
        input.title=[node.name,node.path,node.args].filter(Boolean).join(" · ");
        input.oninput=()=>{node.name=input.value;input.title=[node.name,node.path,node.args].filter(Boolean).join(" · ");refresh();};
        if(focusNode===node) requestAnimationFrame(()=>{input.focus();input.select();});
        if(group){
          row.querySelector(".toggle").onclick=()=>{node.closed=!node.closed;render();};
          row.querySelector(".child").onclick=()=>{
            const child={name:t("新动作","New action"),type:2};
            node.children.push(child);node.closed=false;render(child);
          };
          if(!node.closed){
            const branch=document.createElement("div");
            branch.className="branch";box.append(branch);
            draw(node.children,branch,path+".");
          }
        }
        if(needsPath) row.querySelector(".params").onclick=()=>edit(node);
        row.querySelector(".remove").onclick=()=>{list.splice(index,1);render();};
        const type=row.querySelector(".type");
        type.onclick=()=>popup(type,types.map((_,i)=>({name:typeName(i),image:typeImage(i),selected:node.type===i,value:i})),i=>{
          if(i===node.type)return;
          node.type=i;if(i===0){node.children??=[];node.closed=false;}render();
        });
        box.model=node;
        sortable(row.querySelector(".grip"),box,list,node,tree,()=>render());
        row.classList.toggle("chosen",selections.get(current)===node);
        row.onpointerdown=()=>{
          tree.querySelector(".chosen")?.classList.remove("chosen");row.classList.add("chosen");
          selections.set(current,node);
        };
        row.oncontextmenu=e=>{
          e.preventDefault();
          popup(row,profiles.filter(p=>p!==current).map(p=>({name:p.name,value:p})),p=>{
            p.items.push(structuredClone(node));refresh();notice.textContent=t("已复制到 ","Copied to ")+p.name;
          },false,e);
        };
      });
    }
    draw(current.items,tree,"");
  }
  function labels(){
    document.documentElement.lang=en?"en":"zh-CN";
    $("h1").innerHTML=icon("pencil")+t("脚本配置","Script Configuration");
    $("#language").textContent=t("EN","中文");
    $("#close").innerHTML=icon("x");$("#close").title=t("关闭","Close");
    $("#manage").innerHTML=icon("sliders-horizontal")+t("管理方案","Manage profiles");
    $("#add").innerHTML=icon("plus")+t("添加动作","Add action");
    $("#save").textContent=t("保存","Save");
    $("#open").textContent=t("打开脚本配置","Open editor");
    const dark=document.body.classList.contains("dark");
    $("#theme").className="icon";$("#theme").innerHTML=icon(dark?"sun":"moon");
    $("#theme").title=dark?t("切换到浅色","Light theme"):t("切换到深色","Dark theme");
  }
  $("#theme").onclick=()=>{document.body.classList.toggle("dark");labels();};
  $("#language").onclick=()=>{en=!en;labels();render();};
  $("#save").onclick=save;
  $("#add").onclick=()=>{
    const node={name:t("新动作","New action"),type:2};
    current.items.push(node);render(node);
  };
  $("#close").onclick=()=>{
    const close=()=>{main.hidden=true;$("#open").hidden=false;};
    if(!dirty()){close();return;}
    const d=modal(t("保存更改？","Save changes?"),t("所有方案的修改和当前选择尚未保存。","Profile changes and selection are unsaved."),
      '<button type="button" class="back">'+t("取消","Cancel")+'</button><button type="button" class="discard">'+t("不保存","Discard")+'</button><button class="primary">'+t("保存","Save")+'</button>');
    d.querySelector(".back").onclick=()=>d.close();
    d.querySelector(".discard").onclick=()=>{d.close();close();};
    d.querySelector("form").onsubmit=e=>{e.preventDefault();if(save()){d.close();close();}else d.querySelector(".error").textContent=notice.textContent;};
  };
  $("#open").onclick=()=>{
    main.hidden=false;$("#open").hidden=true;
    profiles=structuredClone(snapshot.profiles);
    current=profiles.find(p=>p.id===snapshot.active);
    tree.scrollTop=0;render();
  };
  // 仅在预览画布内移动和缩放，不调用系统窗口接口。
  document.addEventListener("pointerdown",e=>{
    const bar=e.target.closest("header,.resize");
    if(!bar||e.target.closest("button")||e.button!==0)return;
    const win=bar.closest("main,dialog"),r=win.getBoundingClientRect(),edge=bar.dataset.edge||"";
    bar.setPointerCapture(e.pointerId);
    bar.onpointermove=m=>{
      const dx=m.clientX-e.clientX,dy=m.clientY-e.clientY;
      let x=r.left,y=r.top,w=r.width,h=r.height;
      if(!edge){x+=dx;y+=dy;}
      else{
        const minW=Math.min(620,innerWidth),minH=Math.min(420,innerHeight);
        if(edge.includes("w")){x=Math.max(0,Math.min(r.right-minW,x+dx));w=r.right-x;}
        else w=Math.max(minW,Math.min(innerWidth-x,w+dx));
        if(edge.includes("n")){y=Math.max(0,Math.min(r.bottom-minH,y+dy));h=r.bottom-y;}
        else h=Math.max(minH,Math.min(innerHeight-y,h+dy));
      }
      Object.assign(win.style,{position:"fixed",margin:"0",right:"auto",bottom:"auto",
        left:Math.max(0,Math.min(innerWidth-w,x))+"px",top:Math.max(0,Math.min(innerHeight-h,y))+"px"});
      if(edge)Object.assign(win.style,{width:w+"px",height:h+"px"});
    };
    bar.onlostpointercapture=()=>bar.onpointermove=null;
  });
  for(const edge of ["nw","ne","sw","se"])main.insertAdjacentHTML("beforeend",'<i class="resize '+edge+'" data-edge="'+edge+'"></i>');
  snapshot={profiles:examples.map((p,id)=>({...p,id:id+1})),active:1};
  try{snapshot=JSON.parse(sessionStorage.getItem(key))||snapshot;}catch{}
  labels();$("#open").onclick();
})();
