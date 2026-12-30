const {chromium}=require('playwright');
(async()=>{
let errors=[];const b=await chromium.launch({channel:"chrome",headless:true});
try{
 const p=await b.newPage({viewport:{width:1350,height:850}});
 p.setDefaultTimeout(12000);
 p.on("pageerror",e=>errors.push(String(e)))
 let saved={revision:1,owners:true,creatureQueue:true,aging:true,congestion:true,observe:true,cadence:true,pace:true,adaptive:true,priority:true,cleanup:true};
 let user={id:1,username:"Example",display_name:"Tester",role:"admin",disabled:false};
 const now=Math.floor(Date.now()/1000);
 await p.route("**/api/**",r=>{
 const path=new URL(r.request().url()).pathname;
 const data={"/api/v1/auth/status":{needs_setup:false,local_login_enabled:true,app_version:"v1.21.3"},"/api/v1/auth/me":{user},"/api/v1/instances":{instances:[]}}[path]
 return r.fulfill({status:data?200:404,json:data||{error:{message:"synthetic"}}})});
 await p.route("**/mundo-network/state**",r=>{
 if(r.request().method()==="PUT"){saved=r.request().postDataJSON();saved.revision++}
 return r.fulfill({json:{admin:true,now,saved,live:{at:now,v19:{version:19,trackedCount:1,animals:[{name:"Neck",id:"x",owner:"<i>Teste</i>",distance:14,swaps:1}]},v18:{seen:2,changes:1,routeMs:0.12,hpMs:93,swaps:0,expired:0,overlaps:0,zone:"9,-139",zoneMs:519,writeMs:1200},active:saved.observe,settings:saved,peak:34.3,memory:3000,window:2,paced:42,cleanups:0,promoted:16,deferred:-1,rows:[{name:"<b>Player</b>",batches:19,attempts:20,gap:120,queue:1200,budget:10240,steam:{ping:26,send:4000,receive:40000}}]},history:[{at:now-2,peak:30,queue:500,blocked:0},{at:now,cpu:13.1,peak:34,queue:1200,blocked:0}]}})
 })
 await p.route("https://example.invalid/",r=>r.fulfill({contentType:"text/html; charset=utf-8",body:'<nav class="mantine-AppShell-navbar"></nav><script defer src="/mundo-network/panel.js"></script>'}))
 await p.route("**/panel.js",r=>r.fulfill({contentType:"text/javascript; charset=utf-8",path:require('path').join(__dirname,'panel.js')}))
 await p.goto("https://example.invalid/",{waitUntil:"domcontentloaded"})

 console.log(await p.locator("nav").evaluateAll(els=>els.map(e=>e.className)),(await p.locator("body").innerText()).slice(0,160));
 await p.getByRole('button',{name:"Desempenho de rede"}).click()
 await p.locator("#players").getByText('<b>Player</b>',{exact:true}).waitFor();
 await p.locator("#players").getByText(/Pico da fila/).waitFor();
 await p.locator('#window').selectOption('86400')
 await p.locator('#cards').getByText('93 ms',{exact:true}).waitFor()
 if(process.env.V18_SCREEN)await p.screenshot({path:process.env.V18_SCREEN})
 await p.locator('#ownerTitle').click()
 await p.locator('#animals').getByText('<i>Teste</i>',{exact:true}).waitFor()
 await p.locator('#congestion').uncheck()
 await p.locator('#smartSave').check()
 await p.locator("#adaptive").uncheck();await p.locator("#save").click();
 await p.locator("#status").filter({hasText:/Revisão 2/}).waitFor();
 if(saved.congestion||!saved.creatureQueue||!saved.aging||!saved.smartSave||errors.length)throw Error(errors.join()||"save");if(saved.adaptive || !saved.pace)throw Error("switch")
 await p.setViewportSize({width:360,height:740});
 console.log('dialog',await p.locator("dialog").evaluate(d=>[d.clientWidth,d.scrollWidth]));
 await p.locator("#reset").click();await p.locator("#save").click()
 await p.locator("#status").filter({hasText:/Modo nativo/}).waitFor()
 if(Object.entries(saved).some(([k,v])=>k!=='revision'&&v))throw Error('reset');console.log('PASS',saved)
}finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
