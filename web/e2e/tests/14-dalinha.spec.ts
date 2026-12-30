import { expect, test, type Page } from '@playwright/test'
import type { Role, Schemas } from '../../src/api/types'

const token = 'd'.repeat(32)
const run = 'f'.repeat(32)
const route = '/instances/main/events'
const start = { command: 'dalinha', target: token }
const abort = { command: 'dalinha_abort', target: run }

// Exercise the admin's GET independently of the public SSE stream. No
// command in these tests can reach the running game or the manager.
async function mockManager(page: Page, role: Role = 'admin') {
  const errors: string[] = []
  page.on('pageerror', (error) => errors.push(error.message))
  page.on('console', (message) => { if (message.type() === 'error') errors.push(message.text()) })
  const commands: unknown[] = []
  const instance = {
    id: 'main', name: 'Valheim Lab', config: { world: 'Midgard', port: 2456, name: 'Testing', password: '********', public: false, crossplay: false, save_interval_sec: 1800, game_backups: 4, game_backup_short_sec: 7200, game_backup_long_sec: 43200, backup_keep_last: 5, backup_keep_days: 3, bepinex_enabled: true, backup_before_update: true },
    status: { state: 'running', players_online: 2 },
  }
  const state = {
    connected: true, refuse: false, reads: 0,
    players: [
      { name: 'Lívia', uid: 3, host: 'steam3', dalinha_token: token, afterlife_armed: false },
      { name: 'Ivar', uid: 8, host: 'steam8', dalinha_token: '' },
    ],
    event: { phase: 'idle' } as Schemas['AgentStatus']['dalinha'],
  }
  await page.route('**/api/v1/**', async (request) => {
    const path = new URL(request.request().url()).pathname.slice('/api/v1'.length)
    if (path === '/events') {
      return request.fulfill({ contentType: 'text/event-stream', body: ': heartbeat\n\n' })
    }
    if (path === '/instances/main/agent') {
      state.reads++
      return request.fulfill({ json: {
        connected: state.connected, enabled: true, installed: true,
        status: { ready: true, players: state.players, dalinha: state.event },
      } })
    }
    if (path === '/instances/main/agent/commands') {
      const command = request.request().postDataJSON()
      commands.push(command)
      if (state.refuse) return request.fulfill({ json: { ok: false, message: 'Jogador em combate' } })
      if (command.command === 'encounter_config' && state.event) {
        state.event.settings = command.message
        return request.fulfill({ json: { ok: true, message: '' } })
      }
      if (command.command === 'encounter' && command.message === 'afterlife') {
        state.players[0].afterlife_armed = !state.players[0].afterlife_armed
        state.players[0].dalinha_token = state.players[0].afterlife_armed ? 'e'.repeat(32) : token
        return request.fulfill({ json: { ok: true, message: 'Agendamento atualizado' } })
      }
      state.event = {
        scene_version: state.event?.scene_version,
        settings: state.event?.settings,
        event: command.command === 'encounter' ? command.message : undefined,
        phase: command.command === 'dalinha_abort' ? 'aborted' : 'preparing',
        run_id: run, target_name: 'Lívia',
      }
      return request.fulfill({ json: { ok: true, message: '' } })
    }
    const responses: Record<string, unknown> = {
      '/auth/me': { user: { username: 'Tester', role } },
      '/auth/status': { needs_setup: false },
      '/system': { version: '1.21.3' },
      '/jobs': { jobs: [] },
      '/instances': { instances: [instance] },
      '/instances/main': { instance },
      '/instances/main/status': { status: instance.status },
      '/instances/main/mods': { mods: [], bepinex: {} },
      '/instances/main/players': { online: [], known: [] },
      '/instances/main/lists/admin': { entries: [] },
      '/instances/main/worlds': { worlds: [] },
      '/instances/main/backups': { backups: [] },
      '/instances/main/schedules': { schedules: [] },
    }
    return request.fulfill({ json: responses[path] ?? {} })
  })
  return { state, commands, errors }
}

test('admin selects the live character, starts and aborts by run identifier', async ({ page }, info) => {
  const { state, commands, errors } = await mockManager(page)
  await page.emulateMedia({ colorScheme: 'dark' })
  await page.setViewportSize({ width: 1440, height: 900 })
  await page.goto(route)
  const play = page.getByRole('button', { name: 'Iniciar julgamento' })
  await expect(page.getByRole('tab', { name: 'Eventos' })).toHaveAttribute('aria-selected', 'true')
  await expect(page.getByText(/Os jogadores não precisam instalar nada/)).toBeVisible()
  await expect(page.getByText(/Outros jogadores próximos/)).toBeVisible()
  const scenes = page.getByRole('list', { name: 'Roteiro' }).getByRole('listitem')
  await expect(scenes.nth(1)).toContainText(/Chegada às pedras.*3 m, 20 galinhas.*sentido horário.*6 m, 12 vikings.*bigode grosso.*sentido anti-horário.*Hildir/)
  await expect(scenes.nth(2)).toContainText(/ajoelham.*chão treme.*mensagem/)
  await expect(scenes.nth(3)).toContainText(/20 s.*interagir.*carinho.*Dalinha perdoa você.*dança.*fogos/)
  await expect(scenes.nth(3)).toContainText(/Atacar enquanto Dalinha estiver em cena.*mesmo sem acertar.*tempo acabar.*maldição.*raio.*1 HP.*bigodudos fazem sinal de não.*sem fogos/)
  await expect(scenes.nth(4)).toContainText(/Se sobreviver.*ponto de partida.*Odin se envergonha de você.*Dalinha jamais esquecerá.*Dalinha recebe sua vingança/)
  await expect(page.getByText(/aguarda o fim do combate.*25 m reinicia a contagem.*raio para ficar com 1 HP.*Perigo próximo pode impedir o raio.*pode matar o personagem.*31 s da preparação, mesmo em movimento/)).toBeVisible()
  await expect(play).toBeDisabled()
  await page.getByRole('combobox', { name: 'Jogador' }).click()
  await expect(page.getByRole('option', { name: /Ivar/ })).toHaveAttribute('data-combobox-disabled', 'true')
  await page.getByRole('option', { name: 'Lívia' }).click()
  await expect(page.getByText('“Lívia, seu julgamento chegou.”')).toBeVisible()
  await page.screenshot({ path: info.outputPath('ready.png') })
  state.refuse = true
  await play.click()
  await expect(page.getByText('Jogador em combate')).toBeVisible()
  state.refuse = false
  await play.click()
  await expect(play).toHaveCount(0)
  state.event = { phase: 'ritual', target_name: 'Lívia', run_id: run }
  await expect(page.getByRole('status').filter({ hasText: 'Julgamento em curso' })).toBeVisible()
  await expect(page.getByText('Convocação enviada')).toHaveCount(0)
  await page.screenshot({ path: info.outputPath('active.png') })
  await page.getByRole('button', { name: 'Abortar julgamento' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'Julgamento cancelado' })).toBeVisible()
  await expect(play).toBeDisabled()
  expect(commands).toEqual([start, start, abort])
  expect(errors).toEqual([])
})

test('pet window and curse outcome use the live agent detail', async ({ page }) => {
  const { state, commands, errors } = await mockManager(page)
  state.event = { phase: 'ritual', target_name: 'Lívia', run_id: run, detail: 'Faça carinho em Dalinha em 20 s.' }
  await page.goto(route)
  await expect(page.getByText('Faça carinho em Dalinha em 20 s.')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Abortar julgamento' })).toBeEnabled()
  state.event = { phase: 'completed', target_name: 'Lívia', detail: 'Dalinha amaldiçoou você. Retorno confirmado.' }
  await expect(page.getByText('Dalinha amaldiçoou você. Retorno confirmado.')).toBeVisible()
  await expect(page.getByText('Faça carinho em Dalinha em 20 s.')).toHaveCount(0)
  await expect(page.getByRole('button', { name: 'Iniciar julgamento' })).toBeDisabled()
  expect(commands).toEqual([])
  expect(errors).toEqual([])
})

test('unavailable and expired sessions, missing agent, old agent and empty world', async ({ page }) => {
  const { state, commands, errors } = await mockManager(page)
  await page.goto(route)
  const play = page.getByRole('button', { name: 'Iniciar julgamento' })
  await page.getByRole('combobox', { name: 'Jogador' }).click()
  await page.getByRole('option', { name: 'Lívia' }).click()
  await expect(play).toBeEnabled()
  state.players[0].dalinha_token = 'b'.repeat(32)
  await expect(play).toBeDisabled()
  await expect(page.getByRole('combobox', { name: 'Jogador' })).toHaveValue('')
  state.players[0].dalinha_token = ''
  await expect(page.getByRole('combobox', { name: 'Jogador' })).toBeDisabled()
  state.players = []
  await expect(page.getByText('Nenhum jogador conectado')).toBeVisible()
  state.connected = false
  await expect(page.getByText('Aguardando o mundo e o agente')).toBeVisible()
  state.connected = true
  state.event = undefined
  await expect(page.getByText('Agente sem suporte à Dalinha')).toBeVisible()
  expect(commands).toEqual([])
  expect(errors).toEqual([])
})

test('recovery permits independent events and retries the existing return by run ID', async ({ page }, info) => {
  const { state, commands, errors } = await mockManager(page)
  state.event = { phase: 'recovery', settings: '16383,1,5,1,100,60,40,30,200,120', target_name: 'Lívia', detail: 'Aguardando a reconexão.' }
  await page.goto(route)
  await expect(page.getByText('Retorno pendente')).toBeVisible()
  await page.getByRole('combobox', {name: 'Evento', exact: true}).click()
  await page.getByRole('option',{name:'Chuva de Peixes'}).click()
  await expect(page.getByRole('combobox',{name:'Bioma da chuva'})).toBeVisible()
  const retry = page.getByRole('button', { name: 'Tentar retorno seguro' })
  await expect(retry).toBeDisabled()
  state.event.run_id = run
  await expect(retry).toBeEnabled()
  await page.screenshot({ path: info.outputPath('recovery.png') })
  await retry.click()
  await expect(page.getByRole('button', { name: 'Iniciar evento' })).toBeDisabled()
  expect(commands).toEqual([abort])
  expect(errors).toEqual([])
})

test('duplicate character names remain distinct', async ({ page }) => {
  const { state, commands, errors } = await mockManager(page)
  state.players[1].name = 'Lívia'
  await page.goto(route)
  await page.getByRole('combobox', { name: 'Jogador' }).click()
  await expect(page.getByRole('option', { name: /Lívia · steam8/ })).toHaveAttribute('data-combobox-disabled', 'true')
  await page.getByRole('option', { name: 'Lívia · steam3' }).click()
  await page.getByRole('button', { name: 'Iniciar julgamento' }).click()
  await expect(page.getByRole('button', { name: 'Abortar julgamento' })).toBeVisible()
  expect(commands).toEqual([start])
  expect(errors).toEqual([])
})

test('Dalinha commands are not schedulable', async ({ page }) => {
  const { commands, errors } = await mockManager(page)
  await page.goto('/instances/main/schedules')
  await page.getByRole('button', { name: 'New schedule' }).click()
  await page.getByRole('combobox', { name: 'Kind' }).click()
  await page.getByRole('option', { name: 'Agent command' }).click()
  for (const command of [start.command, abort.command]) {
    await page.getByRole('textbox', { name: 'Command' }).fill(command)
    await page.getByRole('button', { name: 'Create' }).click()
    await expect(page.getByText(/requires a live session and cannot be scheduled/)).toBeVisible()
  }
  expect(commands).toEqual([])
  expect(errors).toEqual([])
})

for (const role of ['viewer', 'operator'] as const) {
  test(role + ' cannot enter the admin event', async ({ page }) => {
    const { state, commands } = await mockManager(page, role)
    await page.goto(route)
    await expect(page.getByText('403', { exact: true })).toBeVisible()
    expect(state.reads).toBe(0)
    await page.goto('/instances/main/players')
    await expect(page.getByRole('tab', { name: /Players/ })).toBeVisible()
    await expect(page.getByRole('tab', { name: 'Eventos' })).toHaveCount(0)
    await expect(page.getByRole('tab', { name: 'Performance' })).toHaveCount(0)
    await page.keyboard.press(']')
    await expect(page).toHaveURL(/\/worlds$/)
    expect(commands).toEqual([])
  })
}

for (const pending_restart of [false, true]) {
  test('world rules respect pending_restart=' + pending_restart, async ({page}, info) => {
    const {errors} = await mockManager(page)
    await page.route('**/api/v1/instances/main', request => {
      if (request.request().method() !== 'PATCH') return request.fallback()
      const data = request.request().postDataJSON()
      expect(data.config.modifiers.combat).toEqual('easy')
      return request.fulfill({json:{instance:{id:'main', ...data, status:{state:'running',players_online:2,pending_restart}}}})
    })
    await page.goto('/instances/main/config')
    const hint = page.getByText(/Choose Normal to reset an override/)
    await expect(hint).toBeVisible()
    await hint.scrollIntoViewIfNeeded()
    await page.screenshot({path:info.outputPath('rules.png')})
    await page.getByRole('combobox', {name:'Combat',exact:true}).click()
    await page.getByRole('option', {name:'Easy',exact:true}).click()
    await page.getByRole('button',{name:'Save changes'}).click()
    await expect(page.getByText(pending_restart ? 'Saved. Some changes require a restart.' : 'Changes saved',{exact:true})).toBeVisible()
    expect(errors).toEqual([])
  })
}
test('configure encounters and manually start a storm by session token', async ({page}, info) => {
  const {state, commands, errors} = await mockManager(page)
  state.event = { phase: 'idle', settings: '16383,1,5,1,100,60,40,30' }
  await page.emulateMedia({colorScheme: 'dark'})
  await page.setViewportSize({width: 1440,height: 900})
  await page.goto(route)
  await page.getByRole('button', { name: 'Configurar eventos' }).click()
  const dialog = page.getByRole('dialog')
  await expect(dialog.getByRole('switch')).toHaveCount(16)
  for (const name of [/Eventos automáticos/, /Saudade do Fenrir/, /Bônus por equipamentos/]) {
    await dialog.getByRole('switch', { name }).press('Space')
  }
  await dialog.getByRole('textbox', {name:/Multiplicador de carvão/}).fill('7')
  await dialog.getByRole('textbox', {name:/Multiplicador \(%/}).fill('50')
  await dialog.getByRole('textbox', {name:'Peixes',exact:true}).fill('80')
  await dialog.getByRole('textbox', {name:/Intervalo/}).fill('20')
  await dialog.getByRole('textbox', {name:/Duração/}).fill('14')
  const save = dialog.getByRole('button',{name:'Salvar configurações'})
  await expect(save).toBeDisabled()
  await dialog.getByRole('textbox', {name:/Duração/}).fill('45')
  await page.screenshot({path:info.outputPath('settings.png')})
  await save.click()
  await expect(dialog).toHaveCount(0)
  const config = { command:'encounter_config', message:'16379,0,7,0,50,80,45,20' }
  expect(commands).toEqual([config])
  await page.getByRole('combobox', {name:'Jogador'}).click()
  await page.getByRole('option', {name:'Lívia'}).click()
  const choice = page.getByRole('combobox', {name:'Evento'})
  await choice.click()
  await expect(page.getByRole('option')).toHaveCount(14)
  await page.getByRole('option',{name:/Fenrir · desativado/}).click()
  const play = page.getByRole('button',{name:'Iniciar evento'})
  await expect(play).toBeDisabled()
  await choice.click()
  await page.getByRole('option',{name:'Chuva de Peixes'}).click()
  await page.screenshot({path:info.outputPath('fish.png')})
  await play.click()
  await page.getByRole('button',{name:'Abortar evento'}).click()
  await expect(play).toBeDisabled()
  expect(commands).toEqual([config, {command:'encounter',target:token,message:'fish'}, abort])
  expect(errors).toEqual([])
})

test('v24 preserves old toggles and schedules or cancels a death scene', async ({page}, info) => {
  const {state, commands, errors} = await mockManager(page)
  await page.setViewportSize({width: 1440, height: 960})
  await page.emulateMedia({colorScheme: 'dark'})
  state.event = {phase:'idle', scene_version:24, settings:'16383,1,5,1,100,60,40,30,200,120,100,50'}
  await page.goto(route)
  await expect(page.getByText(/Requer EnfermeirosDoSus 1.3.0/)).toBeVisible()
  await expect(page.getByText(/F8 libera/)).toBeVisible()
  await page.screenshot({path:info.outputPath('ritual-v24.png')})
  await page.getByRole('button', {name:'Configurar eventos'}).click()
  const dialog = page.getByRole('dialog')
  await expect(dialog.getByRole('switch')).toHaveCount(20)
  for (const name of [/Campanha de Vacinação/, /Esquizofrenia/, /Atendimento de Emergência/, /Quase Morte/]) {
    const toggle = dialog.getByRole('switch', {name})
    await expect(toggle).not.toBeChecked()
    await toggle.press('Space')
  }
  await page.screenshot({path:info.outputPath('settings-v24.png'),animations:'disabled'})
  await dialog.getByRole('button', {name:'Salvar configurações'}).click()
  await expect(dialog).toHaveCount(0)
  await page.getByRole('combobox', {name:'Evento'}).click()
  await expect(page.getByRole('option')).toHaveCount(18)
  await page.getByRole('option',{name:'Experiência de Quase Morte',exact:true}).click()
  await page.getByRole('combobox',{name:'Jogador'}).click()
  await page.getByRole('option',{name:'Lívia'}).click()
  await page.getByRole('button',{name:'Agendar para a próxima morte'}).click()
  await expect(page.getByText('Cena agendada para Lívia')).toBeVisible()
  await page.getByRole('combobox',{name:'Jogador'}).click()
  await page.getByRole('option',{name:'Lívia · agendado'}).click()
  const cancel = page.getByRole('button',{name:'Cancelar agendamento'})
  await expect(cancel).toBeVisible()
  await page.screenshot({path:info.outputPath('afterlife-v24.png')})
  await cancel.click()
  await expect(page.getByText('Cena agendada para Lívia')).toHaveCount(0)
  await expect(page.getByRole('button',{name:'Agendar para a próxima morte'})).toBeDisabled()
  const toggle = {command:'encounter', target:token, message:'afterlife'}
  expect(commands).toEqual([{command:'encounter_config',message:'262143,1,5,1,100,60,40,30,200,120,100,50'},toggle,{...toggle,target:'e'.repeat(32)}])
  expect(errors).toEqual([])
})

for (const [title,id,rule] of [
  ['Campanha de Vacinação','vaccine',/deve estar nas Planícies/],
  ['A Esquizofrenia Viking','visions',/maldição deve estar ativa/],
  ['Atendimento de Emergência','medic',/exige menos de 10%/],
] as const) {
  test('v24 manual event ' + id, async ({page},info) => {
    const {state,commands,errors} = await mockManager(page)
    state.event = {phase:'idle', scene_version:24, settings:'262143,1,5,1,100,60,40,30,200,120,100,50'}
    await page.goto(route)
    await page.getByRole('combobox',{name:'Evento'}).click()
    await page.getByRole('option',{name:title}).click()
    await expect(page.getByText(rule)).toBeVisible()
    await page.getByRole('combobox',{name:'Jogador'}).click()
    await page.getByRole('option',{name:'Lívia'}).click()
    await page.screenshot({path:info.outputPath(id+'.png')})
    await page.getByRole('button',{name:'Iniciar evento'}).click()
    await page.getByRole('button',{name:'Abortar evento'}).click()
    await expect(page.getByRole('button',{name:'Iniciar evento'})).toBeDisabled()
    expect(commands).toEqual([{command:'encounter', target:token, message:id},abort])
    expect(errors).toEqual([])
  })
}

test('v25 shows named captions and effects for all 18 encounters', async ({page}, info) => {
  const {state,commands,errors} = await mockManager(page)
  state.event = {phase:'idle', scene_version:25, settings:'262143,1,5,1,100,60,40,30,200,120,100,50'}
  await page.goto(route)
  const select = page.getByRole('combobox',{name:'Evento'})
  await select.click()
  const options = page.getByRole('option')
  await expect(options).toHaveCount(18)
  const titles = await options.allTextContents()
  for (const title of titles) {
    await page.getByRole('option',{name:title,exact:true}).click()
    await expect(page.getByText(/EnfermeirosDoSus 1\.4\.0/)).toBeVisible()
    await expect(page.getByText(/não precisam instalar nada/)).toHaveCount(0)
    await select.click()
  }
  await page.getByRole('option',{name:'Vingança de Dalinha'}).click()
  await expect(page.getByText(/28 s/)).toBeVisible()
  await page.screenshot({path:info.outputPath('revenge-v25.png')})
  await page.getByRole('button',{name:'Configurar eventos'}).click()
  await expect(page.getByRole('dialog').getByText(/18 eventos/)).toBeVisible()
  await page.screenshot({path:info.outputPath('settings-v25.png'),animations:'disabled'})
  expect(commands).toEqual([])
  expect(errors).toEqual([])
})

test('invalid settings fail closed', async ({page}) => {
  const {state, commands} = await mockManager(page)
  state.event = {phase:'idle',settings:'16383,1,1,0,80,9,91,2'}
  await page.goto(route)
  await expect(page.getByText(/Configuração de eventos inválida/)).toBeVisible()
  await page.getByRole('combobox',{name:'Jogador'}).click()
  await page.getByRole('option',{name:'Lívia'}).click()
  await expect(page.getByRole('button',{name:'Iniciar julgamento'})).toBeDisabled()
  expect(commands).toEqual([])
})

test('admin sees updated verdicts, offline players and duplicate names', async ({page}, info) => {
  const {state, errors} = await mockManager(page)
  await page.emulateMedia({ colorScheme: 'dark' })
  await page.setViewportSize({width:1440,height:1120})
  state.event = {phase:'idle',settings:'16383,1,5,1,100,60,40,30', participants: []}
  await page.goto(route)
  await expect(page.getByText('Nenhum participante registrado neste mundo.')).toBeVisible()
  state.event.participants = [
    {id:'be1200',name:'Lívia',online:true,status:'cursed',updated:1797603300},
    {id:'ffe111',name:'Ivar',online:false,status:'avenged',updated:1797602200},
    {id:'ace222',name:'Ivar',online:true,status:'forgiven',updated:1797601100},
  ]
  const roster = page.getByRole('table',{name:'Participantes da Ascensão'})
  await expect(roster.getByRole('row').filter({hasText:'ffe111'})).toContainText(/Offline.*Vingança cumprida/)
  await expect(roster.getByText('Amaldiçoado')).toBeVisible()
  await page.screenshot({path:info.outputPath('roster.png')})
  state.event.participants[0].status='forgiven'
  await expect(roster.getByText('Perdoado')).toHaveCount(2)
  await expect(roster.getByText('Amaldiçoado')).toHaveCount(0)
  expect(errors).toEqual([])
})

test('admin selects a biome and separate automatic storm limits', async ({page}, info) => {
  const {state, commands, errors} = await mockManager(page)
  state.event = {phase:'idle',settings:'16383,1,5,1,100,60,40,30,200,120'}
  await page.emulateMedia({ colorScheme: 'dark' })
  await page.setViewportSize({width:1440,height:1024})
  await page.goto(route)
  await page.getByRole('button',{name:'Configurar eventos'}).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByRole('textbox',{name:/Máximo de peixes/}).fill('130')
  await dialog.getByRole('textbox',{name:/Tempo máximo/}).fill('85')
  await page.screenshot({path:info.outputPath('caps.png'),animations:'disabled'})
  await dialog.getByRole('button',{name:'Salvar configurações'}).click()
  await expect(dialog).toHaveCount(0)
  await page.getByRole('combobox',{name:'Evento'}).click()
  await page.getByRole('option',{name:'Chuva de Peixes'}).click()
  const select = page.getByRole('combobox',{name:'Bioma da chuva'})
  await expect(select).toHaveValue('Todos os biomas')
  await select.click()
  await expect(page.getByRole('option')).toHaveCount(10)
  await page.getByRole('option',{name:'Mistlands'}).click()
  await expect(page.getByText(/Anglerfish e Pufferfish.*60 peixes em 40 s/)).toBeVisible()
  await expect(page.getByText(/130 peixes e 85 segundos/)).toBeVisible()
  await page.getByRole('combobox',{name:'Jogador'}).click()
  await page.getByRole('option',{name:'Lívia'}).click()
  await page.screenshot({path:info.outputPath('biome.png')})
  await page.getByRole('button',{name:'Iniciar evento'}).click()
  await expect.poll(()=>commands.length).toBe(2)
  expect(commands).toEqual([{command:'encounter_config',message:'16383,1,5,1,100,60,40,30,130,85'},
    {command:'encounter',target:token,message:'fish:mistlands'}])
  expect(errors).toEqual([])
})

for (const blessing of [50, 0]) {
  test('point-based offerings and independent celebrations with blessing setting ' + blessing, async ({page}, info) => {
    const {state, commands, errors} = await mockManager(page)
    state.event = {phase:'idle',settings:'16383,1,5,1,100,60,40,30,200,120,100,' + blessing}
    await page.emulateMedia({ colorScheme: 'dark' })
    await page.setViewportSize({width:1440,height:900})
    await page.goto(route)
    await page.getByRole('combobox',{name:'Evento'}).click()
    await page.getByRole('option',{name:'Chuva de Peixes'}).click()
    await expect(page.getByRole('combobox',{name:'Bioma da chuva'})).toBeVisible()
    await expect(page.getByText(/primeiro participante que acordar/)).toBeVisible()
    await page.getByRole('button',{name:'Configurar eventos'}).click()
    const dialog = page.getByRole('dialog')
    const save = dialog.getByRole('button',{name:'Salvar configurações'})
    await dialog.getByText('Ver chances e pontos por melhoria').click()
    await expect(dialog.getByText(/150 pontos, com 95%/)).toBeVisible()
    await save.scrollIntoViewIfNeeded()
    await page.screenshot({path:info.outputPath('sources.png'),animations:'disabled'})
    const boss = dialog.getByRole('textbox',{name:/Chance após vencer/})
    await boss.fill('101')
    await expect(save).toBeDisabled()
    await boss.fill('0')
    await expect(dialog.getByText(/chuva lendária com 35 peixes raros de qualidade 3 a 5 em 40 s/)).toBeVisible()
    const totem = dialog.getByRole('textbox',{name:/Chance por bênção/})
    await totem.fill('101')
    await expect(save).toBeDisabled()
    await totem.fill('75')
    await dialog.getByRole('textbox',{name:'Multiplicador (%)',exact:true}).fill('0')
    await save.click()
    await expect(dialog).toHaveCount(0)
    expect(commands).toEqual([{command:'encounter_config',message:'16383,1,5,1,0,60,40,30,200,120,0,' + 75}])
    expect(errors).toEqual([])
  })
}

const perfURL = '/instances/main/performance'
const perfEndpoint = '**/api/v1/instances/main/agent/performance'

test('admin inspects performance and windows without duplicate hitches', async ({ page }, info) => {
  const { errors } = await mockManager(page)
  const now = Date.now()
  const at = (i: number) => new Date(now - (180 - i) * 5000).toISOString()
  const samples = Array.from({ length: 181 }, (_, i) => ({
    at: at(i), online: 2, cores:[9.1, 42.2, 6.5, 15.4],
    cpu_pct: 18 + 6 * Math.sin(i / 9) + i % 4, steal_pct: 12 + 4 * Math.cos(i / 8),
    ram_used_mb: 4375 + i * 1.1, ram_total_mb: 15900,
    game: {
      sampled_at: at(i === 91 ? 90 : i),
      window_s: 5, frame_ms: 16.7 + i % 3, peak_ms: i === 90 || i === 91 ? 286 : 26 + i % 11 + 9 * Math.sin(i / 6),
      hitches: i === 90 || i === 91 ? 2 : 0, objects: 499532,
      agent_ms: 14.8, events_ms: 2.9, map_ms: 8.6,
      mods: ['Valheim UI Agent 1.21.3', 'Dogs 0.2.4'],
      players: [{ name: 'Lívia', latency_ms: 68, nearby: 720, send_bps: 2048, recv_bps: 1024 }, { name: 'Ivar' }],
    },
  }))
  const report: Schemas['Performance'] = {
    connected: true, samples,
    saves: [{ at: at(90), duration_ms: 1330, prepare_ms: 209 }],
    backup: { result: 'unchanged', duration_ms: 64, finished_at: at(108) },
  }
  await page.route(perfEndpoint, r => r.fulfill({ json: report }))
  await page.setViewportSize({ width: 1440, height: 1024 })
  await page.emulateMedia({ colorScheme: 'dark' })
  await page.goto(route)
  await page.getByRole('tab', { name: 'Performance' }).click()
  await expect(page).toHaveURL(new RegExp(perfURL + '$'))
  const slider = page.getByRole('slider', { name: 'Inspecionar quadros do servidor' })
  await expect(slider).toHaveAttribute('aria-valuemax', '180')
  const hitches = page.getByRole('table', { name: 'Histórico de pausas' })
  await expect(hitches.getByText('286 ms')).toHaveCount(1)
  await expect(page.getByText('2 em até 15 min')).toBeVisible()
  await expect(page.getByText('68 ms', {exact:true})).toBeVisible()
  await expect(page.getByText('2 KiB/s', {exact:true})).toBeVisible()
  await expect(page.getByText('Backup · Sem alterações')).toBeVisible()
  await page.screenshot({path:info.outputPath('performance.png'),fullPage:true,animations:'disabled'})
  await slider.press('Home')
  await expect(slider).toHaveAttribute('aria-valuenow', '1')
  await slider.press('ArrowRight')
  await expect(slider).toHaveAttribute('aria-valuenow', '2')
  await page.getByText('5 min',{exact:true}).click()
  await expect(hitches.getByText('Nenhuma pausa registrada no período.')).toBeVisible()
  await page.getByText('Mods carregados (2)').click()
  await expect(page.getByText('Dogs 0.2.4')).toBeVisible()
  await page.setViewportSize({width:1280,height:900})
  await expect(page.getByRole('tab',{name: 'Schedules'})).toBeInViewport({ratio: 0.99})
  await page.screenshot({path:info.outputPath('performance-mods.png'),fullPage:true,animations:'disabled'})
  expect(errors).toEqual([])
})

test('performance handles offline and empty data', async ({page}) => {
  const {errors} = await mockManager(page)
  await page.route(perfEndpoint, r => r.fulfill({json:{connected:false,samples:[],saves:[]}}))
  await page.goto(perfURL)
  await expect(page.getByText('Agente desconectado')).toBeVisible()
  await expect(page.getByRole('button',{name:'Limpeza inteligente'})).toBeDisabled()
  await expect(page.getByText('Sem amostras do jogo no período.')).toBeVisible()
  await expect(page.getByText('Medições individuais indisponíveis.')).toBeVisible()
  expect(errors).toEqual([])
})

test('admin can retry a failed performance request', async ({page}) => {
  await mockManager(page)
  await page.route(perfEndpoint, r => r.fulfill({json:{connected:true,samples:[],saves:[]}}))
  await page.route(perfEndpoint, r => r.fulfill({status:503, json:{}}), {times:1})
  await page.goto(perfURL)
  await page.getByRole('button',{name:'Tentar novamente'}).click()
  await expect(page.getByText('Agente conectado')).toBeVisible()
})

for (const role of ['viewer','operator'] as const) {
  test(role + ' cannot request performance', async ({page}) => {
    await mockManager(page, role)
    let requested = false
    await page.route(perfEndpoint, r => { requested = true; return r.fulfill({json:{}}) })
    await page.goto(perfURL)
    await expect(page.getByText('403', {exact:true})).toBeVisible()
    expect(requested).toBe(false)
  })
}

test('performance labels stale samples as historical and hides old players', async ({page}) => {
  const {errors} = await mockManager(page)
  const at = new Date(Date.now() - 120_000).toISOString()
  const report: Schemas['Performance'] = {
    connected:true, saves:[], samples:[{at, online:1, cpu_pct:5, game:{
      sampled_at:at, window_s:5, frame_ms:16, peak_ms:100, hitches:1, agent_ms:7, events_ms:1,
      map_ms:2, objects:310, players:[{name:'Antigo'}], mods:[],
    }}],
  }
  await page.route(perfEndpoint, r => r.fulfill({json: report}))
  await page.goto(perfURL)
  await expect(page.getByText('Coleta atrasada')).toBeVisible()
  await expect(page.getByText(/Dados históricos/)).toBeVisible()
  await expect(page.getByText('Antigo')).toHaveCount(0)
  await expect(page.getByRole('table',{name:'Histórico de pausas'}).getByText('100 ms')).toBeVisible()
  expect(errors).toEqual([])
})

async function mockCleanup(page: Page) {
  const { errors } = await mockManager(page)
  const report: Schemas['CleanupReport'] = {
    world:'Midgard', enabled:false, token, expires_at:new Date(Date.now() + 300000).toISOString(),
    observed:1284, eligible:6,
    items:[{name:'Wood', stacks:3, units:12}, {name:'Resin', stacks:1, units:4}, {name:'Stone', stacks:2, units:13}],
    history:[{at:new Date().toISOString(), source:'manual', removed:14, units:67, skipped:1},
      {at:new Date(Date.now() - 86400000).toISOString(), source:'auto', removed:27, units:120, skipped:2}],
  }
  const commands: unknown[] = []
  const state = { refuse:false, online:true }
  await page.route(perfEndpoint, r => r.fulfill({json:{connected:state.online,samples:[],saves:[]}}))
  await page.route('**/api/v1/instances/main/agent/commands', r => {
    const request = r.request().postDataJSON()
    commands.push(request)
    if (state.refuse) return r.fulfill({json:{ok:false,message:'A prévia foi substituída.'}})
    if (request.command === 'cleanup_enable') report.enabled = true
    if (request.command === 'cleanup_disable') report.enabled = false
    if (request.command === 'cleanup_run') {
      report.eligible = 0
      report.items = []
    }
    return r.fulfill({json:{ok:true,message:request.command === 'cleanup_run' ? 'Aguardando confirmação do jogo.' : '',data:report}})
  })
  await page.setViewportSize({width:1280,height:900})
  await page.emulateMedia({colorScheme:'dark'})
  await page.goto(perfURL)
  const open = page.getByRole('button',{name:'Limpeza inteligente'})
  await expect(open).toBeVisible()
  return { errors, open, report, commands, state, dialog:page.getByRole('dialog') }
}

test('cleanup requires preview and confirmation before manual removal', async ({page},info) => {
  const { errors, open, dialog, commands } = await mockCleanup(page)
  expect(commands).toEqual([])
  await open.click()
  await expect(dialog.getByRole('cell',{name:'Madeira'})).toBeVisible()
  await expect(dialog.getByText('Prévia · 6 pilhas · 29 unidades')).toBeVisible()
  await expect(dialog.getByRole('table',{name:'Histórico de limpeza'}).getByText('Automática')).toBeVisible()
  await page.screenshot({path:info.outputPath('cleanup.png'),animations:'disabled'})
  await dialog.getByRole('button',{name:'Remover agora'}).click()
  const confirm = dialog.getByRole('button',{name:'Confirmar remoção'})
  await expect(confirm).toBeDisabled()
  await dialog.getByRole('checkbox').check()
  await dialog.getByRole('button',{name:'Cancelar'}).click()
  expect(commands).toEqual([{command:'cleanup_preview'}])
  await dialog.getByRole('button',{name:'Remover agora'}).click()
  await expect(confirm).toBeDisabled()
  await dialog.getByRole('checkbox').check()
  await page.screenshot({path:info.outputPath('cleanup-confirm.png'),animations:'disabled'})
  await confirm.click()
  await expect(dialog.getByText('Aguardando confirmação do jogo.')).toBeVisible()
  await expect(dialog.getByRole('button',{name:'Remover agora'})).toBeDisabled()
  expect(commands).toEqual([{command:'cleanup_preview'},{command:'cleanup_run',target:token}])
  expect(errors).toEqual([])
})

test('cleanup warns on future deletions and permits disabling the routine', async ({page},info) => {
  const { errors, open, report, commands, dialog } = await mockCleanup(page)
  report.items = []
  report.eligible = 0
  report.history = []
  await open.click()
  await expect(dialog.getByText('Nenhuma limpeza registrada.')).toBeVisible()
  await expect(dialog.getByRole('button',{name:'Remover agora'})).toBeDisabled()
  await dialog.getByRole('button',{name:'Ativar rotina'}).click()
  await expect(dialog.getByText(/Inclui itens futuros/)).toBeVisible()
  const enable = dialog.getByRole('button',{name:'Confirmar ativação'})
  await expect(enable).toBeDisabled()
  await dialog.getByRole('checkbox').check()
  await page.screenshot({path:info.outputPath('cleanup-auto.png'),animations:'disabled'})
  await enable.click()
  await expect(dialog.getByText('Automática ativa')).toBeVisible()
  await dialog.getByRole('button',{name:'Desativar rotina'}).click()
  await expect(dialog.getByText('Automática desligada')).toBeVisible()
  expect(commands).toEqual([{command:'cleanup_preview'},{command:'cleanup_enable',target:token},{command:'cleanup_disable'}])
  expect(errors).toEqual([])
})

test('cleanup rejects expired previews and never retries a refused deletion', async ({page}) => {
  const { errors, open, report, commands, dialog, state } = await mockCleanup(page)
  report.expires_at = new Date(Date.now() - 1000).toISOString()
  await open.click()
  await expect(dialog.getByRole('button',{name:'Remover agora'})).toBeDisabled()
  await expect(dialog.getByRole('button',{name:'Ativar rotina'})).toBeDisabled()
  report.expires_at = new Date(Date.now() + 300000).toISOString()
  report.token = run
  await dialog.getByRole('button',{name:'Atualizar prévia'}).click()
  await dialog.getByRole('button',{name:'Remover agora'}).click()
  await dialog.getByRole('checkbox').check()
  state.refuse = true
  await dialog.getByRole('button',{name:'Confirmar remoção'}).click()
  await expect(dialog.getByText('A prévia foi substituída.')).toBeVisible()
  state.refuse = false
  await dialog.getByRole('button',{name:'Consultar nova prévia'}).click()
  await expect(dialog.getByRole('button',{name:'Remover agora'})).toBeEnabled()
  expect(commands).toEqual([{command:'cleanup_preview'},{command:'cleanup_preview'},{command:'cleanup_run',target:run},{command:'cleanup_preview'}])
  expect(errors).toEqual([])
})

async function mockModSettings(page: Page, role: Role) {
  const { errors } = await mockManager(page, role)
  const name = 'randyknapp.mods.equipmentandquickslots.cfg'
  const craft = 'local.mundo.craftsync.cfg'
  let allow = 'false'
  const calls: unknown[] = []
  let reads = 0
  let value = 'false'
  await page.route('**/api/v1/instances/main/agent/catalog', r => r.fulfill({json:{events:[],keys:[]}}))
  await page.route('**/api/v1/thunderstore/**', r => r.fulfill({json:{registries:[],categories:[],packages:[],total:0}}))
  await page.route('**/api/v1/instances/main/mods**', async r => {
    const url = new URL(r.request().url()).pathname
    if (url.endsWith('/mods')) return r.fulfill({ json: {
      bepinex: { installed: true, enabled: true }, mods: [
        { id: 9, name: 'MundoCraftSync', owner: 'Local', version: '1.5.0', source: 'manual', enabled: true },
        { id: 7, name: 'EquipmentAndQuickSlotsPlus', owner: 'NooblyCrew', version: '3.1.1', source: 'thunderstore', enabled: true },
      ],
    } })
    if (url.endsWith('/configs')) return r.fulfill({ json: { files: [{ name }, {name:craft}, {name:'Other.cfg'}] } })
    if (url.endsWith('/configs/' + craft)) {
      reads++
      if (r.request().method() === 'PUT') {
        const body = r.request().postDataJSON()
        calls.push(body)
        allow = body.values[0].value
      }
      return r.fulfill({ json: {name:craft, format:'cfg', raw:'', entries:[
        {section:'Balance',key:'QueenDaggerHealth',type:'Single',value:'0.15'},
        {section:'Server',key:'AllowSteamAchievements',type:'Boolean',value:allow,default_value:'false'},
        {section:'Server',key:'RequireClients',type:'Boolean',value:'true'},
      ]} })
    }
    if (!url.endsWith(name)) return r.fallback()
    reads++
    if (r.request().method() === 'PUT') {
      const body = r.request().postDataJSON()
      calls.push(body)
      value = body.values[0].value
    }
    return r.fulfill({ json: { name, format:'cfg', raw:'', entries:[
      { section:'Gravestone', key:'Dont drop equipment on death', type:'Boolean', value },
      { section:'Inventory', key:'Extra rows', type:'Int32', value:'0' },
    ] } })
  })
  await page.goto('/instances/main/mods')
  return { errors, calls, reads: () => reads }
}

test('mod settings search and save the right config', async ({ page }, info) => {
  const {errors,calls,reads} = await mockModSettings(page,'admin')
  await page.emulateMedia({ colorScheme: 'dark' })
  const picker = page.getByRole('combobox',{name:'Buscar mod ou arquivo'})
  await expect(picker).toBeEnabled()
  expect(reads()).toBe(0)
  await picker.fill('equipment')
  await page.getByRole('option',{name:/EquipmentAndQuickSlotsPlus/}).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByLabel('Buscar ajuste').fill('death')
  await expect(dialog.getByText('Extra rows')).toHaveCount(0)
  await dialog.getByRole('switch',{name:'Dont drop equipment on death'}).check({timeout:5000})
  page.once('dialog', d => d.dismiss())
  await page.keyboard.press('Escape')
  await expect(dialog).toBeVisible()
  await page.screenshot({path:info.outputPath('settings-mod.png')})
  await dialog.getByRole('button',{name:'Salvar'}).click()
  await expect(dialog.getByRole('button',{name:'Salvar'})).toBeDisabled()
  await expect(dialog.getByText('Alterações pendentes')).toHaveCount(0)
  expect(calls).toEqual([{values:[{section:'Gravestone',key:'Dont drop equipment on death',value:'true'}]}])
  await page.keyboard.press('Escape')
  await expect(dialog).toHaveCount(0)
  await page.getByRole('button',{name:/Configurar EquipmentAndQuickSlotsPlus/}).click()
  await expect(dialog.getByRole('switch',{name:'Dont drop equipment on death'})).toBeChecked()
  await page.keyboard.press('Escape')
  await expect(dialog).toHaveCount(0)
  await page.evaluate(() => window.scrollTo(0,0))
  await page.screenshot({path:info.outputPath('mods-list.png')})
  expect(errors).toEqual([])
})

test('mod settings keep viewer away from config contents', async ({page}) => {
  const {errors,reads} = await mockModSettings(page,'viewer')
  await expect(page.getByRole('combobox',{name:'Buscar mod ou arquivo'})).toBeDisabled()
  await expect(page.getByRole('button',{name:/Configurar Equipment/})).toHaveCount(0)
  await expect(page.getByRole('button',{name:/Configurar MundoCraftSync/})).toHaveCount(0)
  expect(reads()).toBe(0)
  expect(errors).toEqual([])
})

test('v26 saves only the Steam session policy and restores the player rule', async ({page},info) => {
  const {errors,calls} = await mockModSettings(page,'admin')
  const open = page.getByRole('button',{name:/Configurar MundoCraftSync/})
  await open.click()
  const dialog = page.getByRole('dialog')
  const option = dialog.getByRole('switch',{name:'Permitir conquistas da Steam'})
  await expect(option).not.toBeChecked()
  await expect(dialog.getByText(/1\.5\.0/)).toBeVisible()
  await dialog.getByLabel('Buscar ajuste').fill('conquistas')
  await expect(dialog.getByText('RequireClients')).toHaveCount(0)
  await option.check()
  await page.screenshot({path:info.outputPath('steam-v26.png'),animations:'disabled'})
  const save = dialog.getByRole('button',{name:'Salvar'})
  await save.click()
  await expect(dialog.getByText('Alterações pendentes')).toHaveCount(0)
  await expect(save).toBeDisabled()
  await page.keyboard.press('Escape')
  await expect(dialog).toHaveCount(0)
  await open.click()
  await dialog.getByLabel('Buscar ajuste').fill('AllowSteamAchievements')
  await expect(option).toBeChecked()
  await option.uncheck()
  await save.click()
  await expect(dialog.getByText('Alterações pendentes')).toHaveCount(0)
  await expect(save).toBeDisabled()
  expect(calls).toEqual(['true','false'].map(value => ({values:[{section:'Server',key:'AllowSteamAchievements',value}]})))
  expect(errors).toEqual([])
})
