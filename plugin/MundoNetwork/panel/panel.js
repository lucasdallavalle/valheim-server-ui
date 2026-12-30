(() => {
  'use strict'
  const url='/mundo-network/state'
  const fields=[
    ['observe','Telemetria Steam','Mede conexões do servidor. Desligar restaura o comportamento nativo.'],
    ['cadence','Frequência por jogador','Conta oportunidades de envio e o maior intervalo entre elas.'],
    ['pace','Distribuição por frame','Usa o frame de preparação com dois ou mais jogadores e folga de processamento.'],
    ['adaptive','Orçamento adaptativo','De 10 a 14 KiB por conexão, com compensação limitada para dados em trânsito.'],
    ['creatureQueue','Fila de criaturas','Prioriza atualizações de criaturas a até 64 m ou com golpe em análise.'],
    ['aging','Tempo de espera','Reserva espaço para atualizações que aguardam há 500 ms ou mais.'],
    ['owners','Controle das criaturas','Amostra quem simula cada criatura a cada 5 s e registra trocas.'],
    ['congestion','Congestionamento por jogador','Reduz o lote gradualmente até 6 KiB por conexão congestionada e recupera aos poucos.'],
    ['priority','Prioridade contextual','Antecipa trocas de controle e objetos prioritários próximos em até uma posição.'],
    ['smartSave','Salvamento inteligente','Adia o save automático por até 45 s em combate, sobrecarga ou backup.'],
    ['profile','Medição de mods','Mede Update, FixedUpdate e LateUpdate dos plugins compatíveis. Ative somente para diagnóstico.'],
    ['balance','Distribuição experimental','Necks e três tipos de carbonizados parados e sem alerta detectado. Até uma troca a cada 30 s. Teste em cópia.'],
    ['cleanup','Limpeza periódica','Espera o servidor esvaziar. A partir de 6 GiB permite limpeza em período tranquilo e aos 8 GiB libera imediatamente.']
  ]
  const host=document.createElement('div')
  const dom=host.attachShadow({mode:'open'})
  const open=document.createElement('button')
  open.type='button'
  open.title='Desempenho de rede · MundoFeraDimais'
  open.setAttribute('aria-label','Desempenho de rede')
  open.style.cssText='display:flex;align-items:center;gap:9px;margin:6px 8px;padding:9px;border:1px solid #64748b66;border-radius:7px;background:transparent;font:inherit;font-size:14px;color:inherit;cursor:pointer'
  open.innerHTML='<svg width="18" height="18" viewBox="0 0 20 20" fill="none" stroke="currentColor" stroke-width="1.8"><path d="M0 11h5l3-8 4 14 3-6h5"/></svg><span>Rede</span>'
  const dlg=document.createElement('dialog')
  document.body.append(host)
  dom.append(dlg)
  dlg.innerHTML=`<style>
    *{box-sizing:border-box}dialog{color:#e5ebf4;background:#10151d;border:1px solid #36404e;border-radius:16px;width:min(1050px,96vw);max-height:92dvh;padding:clamp(14px,3vw,30px);font:14px/1.5 Geist,system-ui,sans-serif;overflow:auto;color-scheme:dark}
    dialog::backdrop{background:#05070dc9}header,footer,.flex{display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap}
    h2,h3,p{margin:0}h2{font-size:23px}h3{font-size:16px;margin:18px 0 8px}small,p{color:#abbacc;font-size:13px}button{border:1px solid #475569;border-radius:7px;background:#202937;color:inherit;padding:9px 14px;font:inherit;cursor:pointer}button:disabled{opacity:.52;cursor:default}
    #save{background:#8fe3ce;color:#092e27;border-color:transparent;font-weight:650}
    #status{color:#93edcd;margin:14px 0}#status[data-alert="true"]{color:#ffc780}
    section{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,265px),1fr));gap:10px}article,label{background:#18212d;border:1px solid #303c4d;border-radius:10px;padding:13px}
    strong{overflow-wrap:anywhere;display:block;font-size:23px;font-variant-numeric:tabular-nums}
    label{display:grid;grid-template-columns:22px 1fr;gap:5px;align-content:start}input{accent-color:#89e9ce;width:16px;height:16px;margin:3px 0}label small{grid-column:2}
    .table{overflow:auto}table{color:#e5ebf4;width:100%;border-collapse:collapse;white-space:nowrap;font-size:13px;text-align:right}
    td,th{padding:9px;border-bottom:1px solid #334155;font-variant-numeric:tabular-nums}th{color:#abbacc}td:first-child,th:first-child{text-align:left}
    canvas{width:100%;height:78px;display:block;margin:10px 0;background:#0d121a;border-radius:7px}footer{margin-top:16px}
  </style>
  <header><div><small>MundoFeraDimais · Servidor · v19</small><h2>Desempenho de rede</h2></div><button id="close">Fechar ×</button></header>
  <p id="status" role="status">Consultando o servidor…</p>
  <section id="cards"></section>
  <h3>Conexões</h3><div class="table" id="players"></div>
  <details style="margin-top:14px"><summary id="ownerTitle">Criaturas e responsáveis</summary>
  <p>Amostra de até 32 criaturas, com prioridade para trocas recentes. A distância é até o jogador responsável.</p>
  <div class="table" id="animals"></div></details>
  <h3>Histórico de desempenho</h3>
  <select id="window" aria-label="Período" style="padding:6px;margin-bottom:8px"><option value="1800">30 minutos</option><option value="21600">6 horas</option><option value="86400">24 horas</option></select>
  <p id="report"></p><p id="range"></p><canvas width="1000" height="100" aria-label="Fila máxima e picos de frame ao longo do tempo"></canvas>
  <p id="stats"></p><p id="events"></p>
  <h3>Controles do servidor</h3><section id="controls"></section>
  <details id="experimental" hidden style="margin-top:16px"><summary>Pré-geração de terreno · experimental</summary>
  <p>Somente com o servidor vazio. Altera o mundo permanentemente. Use em cópia primeiro. Salvar outra configuração cancela o pedido pendente.</p>
  X <input id="zx" type="number" min="-150" max="150" style="width:80px;height:30px"> Y <input id="zy" type="number" min="-150" max="150" style="width:80px;height:30px">
  <select id="batch" aria-label="Área de pré-geração"><option value="ash">Ashlands · até 3 × 3 zonas</option><option value="one">Uma zona · qualquer bioma</option></select>
  <button id="generate">Gerar</button> <span id="lab"></span></details>
  <footer><p id="hint" role="status"></p><div class="flex"><button id="reset">Modo nativo</button><button id="save">Salvar alterações</button></div></footer>`
  const el=id=>dlg.querySelector('#'+id)
  for(const [k,title,help] of fields){
    const label=document.createElement('label')
    label.innerHTML='<input type="checkbox" id="'+k+'"><b>'+title+'</b><small>'+help+'</small>'
    el('controls').append(label)
  }
  let current,dirty=false,admin=false,timer,seq=0
  const fmt=(x,d=0)=>Number.isFinite(x)?x.toLocaleString('pt-BR',{maximumFractionDigits:d}):'—'
  const clock=x=>new Date(x*1000).toLocaleTimeString('pt-BR')
  function controls(){
    for(const [k] of fields){
      if(k!=='observe'&&!el('observe').checked)el(k).checked=false
      el(k).disabled=!admin||(k!=='observe'&&!el('observe').checked)
    }
    el('save').disabled=!admin||!dirty
    el('reset').disabled=!admin
  }
  el('controls').onchange=()=>{dirty=true;controls()}
  el('reset').onclick=()=>{el('observe').checked=false;dirty=true;controls();el('hint').textContent='Salve para suspender os ajustes.'}
  let points=[],initial=true
  el('window').onchange=()=>graph(points.filter(p=>Date.now()/1000-p.at<Number(el('window').value)))
  function graph(data){
    const maxOf=k=>data.reduce((v,p)=>Math.max(v,p[k]||0),0)
    const total=k=>data.reduce((v,p)=>v+(p[k]||0),0)
    const worst=k=>data.reduce((a,p)=>(p[k]||0)>(a[k]||0)?p:a,{})
    const z=worst('zoneMs'),m=worst('modPeak')
    el('report').textContent=[
      'Picos por janela de 10 s','Espera de objetos '+fmt(maxOf('waitMs'))+' ms',
      'Reordenações de criaturas '+fmt(total('moved'))+' · por espera '+fmt(total('aged'))+' · lotes limitados '+fmt(total('limited')),'CPU steal '+(data.some(p=>p.cpu!=null)?fmt(maxOf('cpu'),1)+'%':'—'),
      'Intervalo '+fmt(maxOf('gap'))+' ms','Save '+fmt(maxOf('save'))+' ms',
      'Dano observado '+total('hits')+' · quedas de vida '+total('changes')+' · maior espera '+fmt(maxOf('delay'))+' ms',
      z.zone&&('Zona '+z.zone+' · '+fmt(z.zoneMs)+' ms'),m.mod&&('Mod '+m.mod+' · '+fmt(m.modPeak,2)+' ms')
    ].filter(Boolean).join('   /   ')

    const c=dlg.querySelector('canvas'),g=c.getContext('2d')
    g.clearRect(0,0,c.width,c.height)
    const percentile=(list,q)=>{const v=list.filter(Number.isFinite).sort((a,b)=>a-b);return v.length>=20?fmt(v[Math.ceil(q*v.length)-1],1):'—'}
    const samples=data.filter(p=>p.players>0&&p.revision===current.revision)
    const ping=samples.map(p=>p.ping),wait=samples.map(p=>p.wait)
    el('stats').textContent=samples.length<20?'Percentis após 20 amostras com jogadores na mesma revisão.':
      'P95 / P99 dos piores valores por amostra · Ping '+percentile(ping,.95)+' / '+percentile(ping,.99)+' ms · Espera '+percentile(wait,.95)+' / '+percentile(wait,.99)+' ms · Objetos adiados (máx.) '+fmt(Math.max(...samples.map(p=>p.backlog||0)))
    const first=data[0]?.at,last=data.at(-1)?.at
    if(!first){el('range').textContent='Sem amostras recentes.';el('events').textContent='';return}
    const max=Math.max(50,...data.map(p=>p.peak))
    for(const [key,top,color] of [['peak',max,'#ffbd80'],['queue',14336,'#74dbc6']]){
      g.beginPath();g.strokeStyle=color;g.lineWidth=2
      data.forEach((p,i)=>{
        const x=(p.at-first)*998/Math.max(1,last-first),y=97-93*Math.min(1,p[key]/top)
        if(!i||p.at-data[i-1].at>21)g.moveTo(x,y);else g.lineTo(x,y)
      });g.stroke()
    }
    el('range').textContent=clock(first)+' – '+clock(last)+' · Verde: fila até 14 KiB · Laranja: frame até '+fmt(max)+' ms'
    const events=data.filter(p=>p.blocked||p.peak>100||p.wait>35||p.delay>250||p.gap>250||p.cpu>10)
    el('events').textContent=events.length?'Últimos alertas · '+events.slice(-3).map(p=>clock(p.at)+' · '+(p.delay>250?'vida '+fmt(p.delay)+' ms':p.gap>250?'intervalo '+fmt(p.gap)+' ms':p.cpu>10?'CPU steal '+fmt(p.cpu,1)+'%':p.blocked?p.blocked+' bloqueios':p.wait>35?'fila '+fmt(p.wait)+' ms':fmt(p.peak)+' ms')).join('   /   '):'Sem alertas nesta janela.'
  }
  function render({saved,live,history,now,admin:allowed}){
    admin=allowed
    const fresh=live&&Math.abs(now-live.at)<12
    const ok=fresh&&live.v19?.version===19&&!live.fault&&fields.every(([k])=>saved[k]===live.settings[k])&&saved.revision===live.settings.revision&&['preGenerate','ashBatch','zoneX','zoneY','request'].every(k=>saved[k]===live.settings[k])
    el('status').dataset.alert=String(!ok||!!live?.pressure)
    el('status').textContent='Revisão '+saved.revision+' salva · '+(!fresh?'Sem confirmação recente do servidor':live.fault?'Proteção ativa · '+live.fault:live.v19?.version!==19?'Aguardando plugin v19':!ok?'Aguardando aplicação · servidor na revisão '+live.settings.revision:!live.active?'Modo nativo confirmado':(live.pressure?'Proteção de carga ativa':'Configuração aplicada')+' · '+clock(live.at))
    if(!dirty){
      current=saved
      for(const [k] of fields)el(k).checked=saved[k]
      el('hint').textContent=!admin?'Somente administradores podem alterar.':'Alterações aplicadas sem reiniciar.'
    }else if(current.revision!==saved.revision){el('hint').textContent='A configuração mudou. Reabra antes de salvar.';admin=false}
    controls()
    const cards=el('cards'),table=el('players')
    cards.replaceChildren();table.replaceChildren()
    el('animals').replaceChildren()
    el('ownerTitle').textContent='Criaturas e responsáveis'
    for(const p of history||[]){
      while(points.length && points.at(-1).at>=p.at)points.pop()
      const prev=points.at(-1)
      if(prev&&Math.floor(prev.at/10)===Math.floor(p.at/10)&&prev.players===p.players&&prev.revision===p.revision)points.pop()
      points.push(p)
    }
    initial=false
    points=points.filter(p=>now-p.at<86400)
    graph(points.filter(p=>now-p.at<Number(el('window').value)))
    el('experimental').hidden=!admin
    el('generate').disabled=!admin||dirty||!ok||!saved.observe||live?.rows?.length!==0
    el('lab').textContent=(saved.preGenerate?'Pedido '+saved.request+' · '+saved.zoneX+', '+saved.zoneY+' · ':'')+(live?.v18?.lab||'')
    if(!fresh||!live.active){table.textContent='Sem telemetria ativa.';return}
    function card(title,value,desc){
      const a=document.createElement('article')
      a.innerHTML='<small></small><strong></strong><p></p>'
      ;[title,value,desc].forEach((s,i)=>a.children[i].textContent=s)
      cards.append(a)
    }
    const net=live.v19||{}
    if(live.settings.owners){
      el('ownerTitle').textContent='Criaturas e responsáveis · '+fmt(net.trackedCount)+' monitoradas'
      const t=document.createElement('table')
      for(const row of [['Criatura','Identificador','Responsável','Distância','Trocas'],...(net.animals||[]).map(a=>[a.name,a.id,a.owner,fmt(a.distance)+' m',fmt(a.swaps)])]){
        const tr=t.insertRow()
        for(const value of row)tr.insertCell().textContent=value
      }
      el('animals').append(t)
    }else el('animals').textContent='Monitoramento desativado.'
    const v=live.v18||{},last=points.at(-1)
    card('Balanceamento',fmt(v.transfers)+' trocas',live.settings.balance?'Experimental · sessão atual':'Desativado')
    card('CPU steal',last?.cpu==null?'—':fmt(last.cpu,1)+'%', 'Pico da janela · '+(v.backup?'backup em curso':'host da VPS'))
    card('Combate · vida observada',v.changes?fmt(v.hpMs)+' ms':'—',fmt(v.seen)+' golpes encaminhados · '+fmt(v.changes)+' quedas de vida · '+fmt(v.overlaps)+' sobrepostos · '+fmt(v.swaps)+' trocas de dono · '+fmt(v.expired)+' sem confirmação')
    card('Processamento do golpe',v.seen?fmt(v.routeMs,2)+' ms':'—','RPC no servidor · golpes locais podem ficar invisíveis')
    card('Salvamento',v.held?'Adiado '+fmt(v.held)+' s':v.saves?fmt(v.saveMs)+' ms':'—','Gravação em segundo plano · '+fmt(v.writeMs)+' ms')
    card('Geração de terreno',v.zone||'—','Zona mais lenta · '+fmt(v.zoneMs)+' ms')
    card('Impacto dos mods',v.mods||'—',live.settings.profile?fmt(net.methods)+' métodos · pico '+fmt(v.modPeak,2)+' ms · total '+fmt(v.modMs,2)+' ms':'Medição opcional')
    card('Pior frame da janela',fmt(live.peak,1)+' ms',fmt(live.memory)+' MiB residentes · '+fmt(live.window,1)+' s de amostra')
    card('Ciclos antecipados',fmt(live.paced),fmt(live.promoted)+' ajustes de prioridade nesta sessão')
    card('Limpeza de recursos',live.deferred>=0?'Adiada '+fmt(live.deferred)+' s':fmt(live.cleanups)+' na sessão',live.lastClean?clock(live.lastClean)+' · pico de '+fmt(live.cleanPeak)+' ms em 15 s':'Nenhuma limpeza registrada')
    if(!live.rows.length){table.textContent='Sem jogadores conectados.';return}
    for(const p of live.rows){
      const s=p.steam||{}
      const summary=document.createElement('p')
      const link=p.steam?(p.restricted?'Proteção da conexão ativa':'Steam disponível'):'Steam sem leitura · orçamento padrão'
      summary.textContent=p.name+' · '+link+' · Pico da fila: '+fmt(p.queuePeak)+' B'
      summary.style.marginTop='14px'
      table.append(summary)
      const d=p.delivery||{}
      const delivery=document.createElement('p')
      delivery.textContent='Reordenações de criaturas '+fmt(d.moved)+' · por espera '+fmt(d.aged)+' · espera máxima '+fmt(d.waitMs)+' ms · lotes limitados '+fmt(d.limited)
      table.append(delivery)
      const data=[['Jogador',p.name],['Ping / variação (ms)',fmt(s.ping)+' / '+fmt(s.jitter,1)],['Qualidade local / remota (%)',fmt(s.quality,1)+' / '+fmt(s.remote,1)],['Envio / entrada (KiB/s)',fmt(s.send/1024,1)+' / '+fmt(s.receive/1024,1)],['Fila / orçamento (B)',fmt(p.queue)+' / '+fmt(p.budget)],['Espera (ms)',fmt(s.delay,1)],['Pendentes / em trânsito (B)',fmt(s.pending)+' / '+fmt(s.flight)],['Bloqueios',fmt(p.blocked)]]
      const grid=rows=>{const t=document.createElement('table');for(const head of [true,false]){const tr=t.insertRow();for(const pair of rows){const cell=document.createElement(head?'th':'td');cell.textContent=pair[head?0:1];tr.append(cell)}}table.append(t)}
      grid(data)
      grid([['Zona',p.sector||'—'],['Objetos na região',fmt(p.areaObjects)],['Criaturas sob controle',fmt(p.animals)],['Transferências na sessão (global)',fmt(v.transfers)]])
      grid([['Objetos sob controle na área',fmt(p.ownedNearby)],['Candidatos / adiados (máx.)',fmt(p.candidates)+' / '+fmt(p.backlog)],['Tentativas/s',live.settings.cadence?fmt(p.attempts/live.window,1):'—'],['Lotes/s',fmt(p.batches/live.window,1)],['Maior intervalo (ms)',live.settings.cadence&&p.gap?fmt(p.gap):'—'],['Taxa Steam (KiB/s)',fmt(s.rate/1024,1)]])
    }
  }
  async function refresh(write=false,zone={}){
    const ticket=++seq
    clearTimeout(timer)
    if(write)el('save').disabled=true
    try{
      const opts=write?{method:'PUT',headers:{'Content-Type':'application/json','X-Requested-With':'valheim-ui'},body:JSON.stringify({revision:current.revision,...zone,...Object.fromEntries(fields.map(([k])=>[k,el(k).checked]))})}:{}
      const resp=await fetch(url+'?history='+(initial?'1':'0'),{...opts,cache:'no-store',signal:AbortSignal.timeout(5500)})
      if(ticket!==seq)return
      if(resp.status===401){dlg.close();open.remove();return}
      if(!resp.ok)throw Error(resp.status===409?'Revisão alterada. Reabra o painel.':'Falha na consulta ou gravação ('+resp.status+').')
      const data=await resp.json()
      if(ticket!==seq)return
      if(write)dirty=false
      render(data)
    }catch(e){if(ticket===seq){el('status').textContent=e.message;el('status').dataset.alert='true';controls()}}
    finally{if(ticket===seq&&dlg.open)timer=setTimeout(refresh,3000)}
  }
  el('generate').onclick=()=>{
    const zoneX=el('zx').valueAsNumber,zoneY=el('zy').valueAsNumber
    if(!Number.isInteger(zoneX)||!Number.isInteger(zoneY)||zoneX**2+zoneY**2>22500){el('lab').textContent='Zona inválida';return}
    const ashBatch=el('batch').value==='ash'
    if(confirm('Gerar permanentemente '+(ashBatch?'até 9 zonas com centro nas Ashlands ao redor de ':'uma zona em ')+zoneX+', '+zoneY+' em MundoFeraDimais?'))refresh(true,{preGenerate:true,ashBatch,zoneX,zoneY})
  }
  el('save').onclick=()=>refresh(true)
  el('close').onclick=()=>dlg.close()
  dlg.onclose=()=>{seq++;clearTimeout(timer);dirty=false;el('players').replaceChildren()}
  open.onclick=()=>{initial=true;points=[];dlg.showModal();refresh()}
  function mount(){
    const nav=document.querySelector('.mantine-AppShell-navbar,nav[class*="navbar"]')
    if(!nav){if(dlg.open)dlg.close();open.remove();return}
    if(!open.isConnected)nav.prepend(open)
    open.lastChild.hidden=nav.offsetWidth<100
  }
  mount();setInterval(mount,1500)
})()
