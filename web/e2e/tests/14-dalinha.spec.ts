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
      { name: 'Lívia', uid: 3, host: 'steam3', dalinha_token: token },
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
      state.event = {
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

test('recovery blocks new events and retries the existing return by run ID', async ({ page }, info) => {
  const { state, commands, errors } = await mockManager(page)
  state.event = { phase: 'recovery', target_name: 'Lívia', detail: 'Aguardando a reconexão.' }
  await page.goto(route)
  await expect(page.getByText('Retorno pendente')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Iniciar julgamento' })).toHaveCount(0)
  const retry = page.getByRole('button', { name: 'Tentar retorno seguro' })
  await expect(retry).toBeDisabled()
  state.event.run_id = run
  await expect(retry).toBeEnabled()
  await page.screenshot({ path: info.outputPath('recovery.png') })
  await retry.click()
  await expect(page.getByRole('button', { name: 'Iniciar julgamento' })).toBeDisabled()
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
