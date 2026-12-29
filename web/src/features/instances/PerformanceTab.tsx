import { useState } from 'react'
import { Alert, Button, Center, Group, Loader, SegmentedControl, Stack, Text, Title } from '@mantine/core'
import { useQuery } from '@tanstack/react-query'
import { IconActivity, IconCpu, IconDevices, IconRefresh, IconUsers } from '@tabler/icons-react'
import { api } from '../../api/client'
import type { Schemas } from '../../api/types'
import { DataTable, SectionCard, StatStrip, StatusPill } from '../../ui'
import classes from './PerformanceTab.module.css'
import { CleanupDialog } from './CleanupDialog'

type Report = Schemas['Performance']
type Sample = Report['samples'][number]
type Game = NonNullable<Sample['game']>
type Reading = { game: Game; host: Sample }

const clock = new Intl.DateTimeFormat('pt-BR', { timeStyle: 'medium' })
const stamp = new Intl.DateTimeFormat('pt-BR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit', second: '2-digit' })
const number = new Intl.NumberFormat('pt-BR', { maximumFractionDigits: 1 })
const format = (value?: number, suffix = '') => value == null ? '—' : number.format(value) + suffix
const pct = (value?: number) => format(value, '%')
const rate = (value?: number) => value == null ? '—' : format(value / 1024, ' KiB/s')
const ms = (value?: number) => format(value, ' ms')
const gib = (mb?: number) => mb == null ? '—' : format(mb / 1024, ' GiB')
const time = (at: string) => clock.format(Date.parse(at))
const dateTime = (at: string) => stamp.format(Date.parse(at))
const backupNames: Record<string, string> = {
  saved: 'Arquivado', unchanged: 'Sem alterações', pending: 'Pendente', busy: 'Ocupado', failed: 'Falha',
}

function FrameHistory({ rows }: { rows: Reading[] }) {
  const [selected, setSelected] = useState<string>()
  if (!rows.length) return <Text size="sm" c="dimmed">Aguardando medições de quadros do agente.</Text>
  const index = rows.findIndex(({ game }) => game.sampled_at === selected)
  const active = index < 0 ? rows.length - 1 : index
  const { game, host } = rows[active]
  const max = Math.max(100, ...rows.map((r) => r.game.peak_ms))
  const first = Date.parse(rows[0].game.sampled_at)
  const last = Date.parse(rows[rows.length - 1].game.sampled_at)
  const x = (g: Game) => last === first ? 500 : 5 + (Date.parse(g.sampled_at) - first) * 990 / (last - first)
  const inspect = (i: number) => setSelected(rows[i].game.sampled_at)
  return (
    <Stack gap="xs">
      <Group gap="md">
        <Text size="xs"><span className={classes.key} />Média</Text>
        <Text size="xs"><span className={classes.key} data-peak />Pico</Text>
        <Text size="xs"><span className={classes.key} data-hitch />Pico ≥ 100 ms</Text>
        <Text size="xs" c="dimmed" ml="auto">Escala até {ms(max)}</Text>
      </Group>
      <div className={classes.chart} role="slider" aria-label="Inspecionar quadros do servidor"
        aria-valuemin={1} aria-valuemax={rows.length} aria-valuenow={active + 1}
        aria-valuetext={time(game.sampled_at) + ', média de ' + ms(game.frame_ms) + ', pico de ' + ms(game.peak_ms)}
        tabIndex={0}
        onKeyDown={(event) => {
          if (event.key === 'ArrowLeft') inspect(Math.max(0, active - 1))
          else if (event.key === 'ArrowRight') inspect(Math.min(rows.length - 1, active + 1))
          else if (event.key === 'Home') inspect(0)
          else if (event.key === 'End' || event.key === 'Escape') setSelected(undefined)
          else return
          event.preventDefault()
        }}
        onPointerMove={(event) => {
          const rect = event.currentTarget.getBoundingClientRect()
          const pos = (event.clientX - rect.left) * 1000 / rect.width
          inspect(rows.reduce((i, row, j) => Math.abs(x(row.game) - pos) < Math.abs(x(rows[i].game) - pos) ? j : i, 0))
        }}
        onPointerLeave={() => setSelected(undefined)}>
        <svg viewBox="0 0 1000 110" preserveAspectRatio="none" aria-hidden>
          {[10, 35, 60, 85, 110].map(y => <line key={y} x1={0} x2={1000} y1={y} y2={y} stroke="var(--vh-border)" />)}
          {rows.map(({ game: g }) => (
            <g key={g.sampled_at} transform={'translate(' + x(g) + ' 110)'} strokeWidth={Math.min(9, 700 / rows.length)}>
              <line y2={-100 * g.peak_ms / max} stroke={g.peak_ms >= 100 ? 'var(--vh-ember)' : 'var(--vh-frost)'} />
              <line y2={-100 * g.frame_ms / max} stroke="var(--vh-moss)" />
            </g>
          ))}
          <line x1={x(game)} x2={x(game)} y2={110} stroke="var(--vh-text)" strokeDasharray="3 3" />
        </svg>
      </div>
      <Group justify="space-between">
        <Text size="xs" c="dimmed">{time(rows[0].game.sampled_at)}</Text>
        <Text size="xs" c="dimmed">{rows.length} {rows.length === 1 ? 'amostra' : 'amostras'}</Text>
        <Text size="xs" c="dimmed">{time(rows[rows.length - 1].game.sampled_at)}</Text>
      </Group>
      <Group gap="sm" className={classes.readout}>
        <strong>{time(game.sampled_at)}</strong>
        <span>Média {ms(game.frame_ms)}</span><span>Pico {ms(game.peak_ms)}</span>
        <span>Steal {pct(host.steal_pct)}</span><span>Agente {ms(game.agent_ms)}</span><span>Online {host.online}</span>
      </Group>
    </Stack>
  )
}

function Diagnostics({ data, received, id }: { data: Report; received: number; id: string }) {
  const [period, setPeriod] = useState('15')
  const { samples, backup } = data
  const latest = samples?.at(-1)
  const start = latest && Date.parse(latest.at) - Number(period) * 60000
  const window = (samples ?? []).filter((s) => Date.parse(s.at) >= start)
  // Multiple dashboard polls can observe the same completed agent window.
  const readings = new Map<string, Reading>()
  for (const host of window) {
    if (host.game && !readings.has(host.game.sampled_at))
      readings.set(host.game.sampled_at, { host, game: host.game })
  }
  const rows = Array.from(readings.values())
  const hitches = rows.filter(({ game }) => game.hitches > 0).reverse()
  const count = hitches.reduce((sum, { game }) => sum + game.hitches, 0)
  const stale = latest && received - Date.parse(latest.at) > 30_000
  const live = data.connected && !stale
  const game = live ? latest?.game : undefined
  const trend = (key: 'cpu_pct' | 'steal_pct' | 'ram_used_mb') =>
    window.every((s) => s[key] != null) ? window.map((s) => s[key]!) : undefined
  const saves = [...(data.saves ?? [])].sort((a, b) => Date.parse(b.at) - Date.parse(a.at))
  return (
    <Stack className={classes.tab} gap="md">
      <Group justify="space-between">
        <Group gap="sm">
          <Title order={2} size="h3">Desempenho</Title>
          <StatusPill color={live ? 'moss' : 'gray'}>
            {!data.connected ? 'Agente desconectado' : stale ? 'Coleta atrasada' : 'Agente conectado'}
          </StatusPill>
          <Text size="xs" c="dimmed">{latest ? 'Última coleta às ' + dateTime(latest.at) + ' · hora local' : 'Aguardando a primeira coleta'}</Text>
        </Group>
        <Group gap="sm">
          <CleanupDialog key={id} id={id} online={!!live} />
          <SegmentedControl size="xs" aria-label="Período dos gráficos" value={period} onChange={v => setPeriod(String(v))}
            data={['5', '15', '30'].map(value => ({ value, label: value + ' min' }))} />
        </Group>
      </Group>
      {!live && latest && (
        <Alert color="straw">Dados históricos. Os gráficos terminam na última coleta disponível.</Alert>
      )}
      <StatStrip minCellWidth={165} items={[
        { label: 'CPU da VPS', value: pct(latest?.cpu_pct), icon: <IconCpu size={15} />, hint: 'Uso sem CPU steal', spark: trend('cpu_pct'), sparkFormat: pct },
        { label: 'CPU steal', value: pct(latest?.steal_pct), hint: 'Tempo retido pelo host', accent: 'var(--vh-ember)', spark: trend('steal_pct'), sparkFormat: pct },
        { label: 'RAM da VPS', value: gib(latest?.ram_used_mb), hint: latest?.ram_total_mb ? 'Total de ' + gib(latest.ram_total_mb) : 'Total indisponível', icon: <IconDevices size={15} />, spark: trend('ram_used_mb'), sparkFormat: gib },
        { label: 'Intervalo entre quadros', value: ms(game?.frame_ms), icon: <IconActivity size={15} />, hint: game ? 'Pico de ' + ms(game.peak_ms) : 'Sem medição recente', spark: rows.map(r => r.game.frame_ms), sparkFormat: ms },
        { label: 'Objetos no mundo', value: format(game?.objects), icon: <IconUsers size={15} />, hint: live && latest ? 'Jogadores online · ' + format(latest.online) : 'Sem dados ao vivo' },
      ]} />
      <div className={classes.layout}>
        <SectionCard title="Quadros do servidor" description="Passe o mouse ou use as setas para consultar um instante.">
          <FrameHistory rows={rows} />
        </SectionCard>
        <SectionCard title="Uso por núcleo" description="Última medição da VPS">
          <Stack gap="sm" className={classes.cores}>
            {latest?.cores?.length ? latest.cores.map((value, i) => (
              <div key={i} className={classes.core}>
                <span>CPU {i}</span>
                <span className={classes.track}><span style={{width: Math.max(0, Math.min(100, value)) + '%'}} /></span>
                <strong>{pct(value)}</strong>
              </div>
            )) : <Text size="sm" c="dimmed">Dados por núcleo indisponíveis.</Text>}
          </Stack>
          <Text mt="md" size="xs" c="dimmed">CPU steal indica o tempo em que a VPS aguardou o processador físico.</Text>
        </SectionCard>
        <SectionCard title="Histórico de pausas" flush
          description="Intervalos de pelo menos 100 ms entre quadros do servidor."
          actions={<Text size="sm" fw={600}>{rows.length ? count : '—'} em até {period} min</Text>}>
          <DataTable aria-label="Histórico de pausas" rows={hitches} rowKey={r => r.game.sampled_at} minWidth={420} maxHeight={216}
            empty={rows.length ? 'Nenhuma pausa registrada no período.' : 'Sem amostras do jogo no período.'}
            columns={[
              { key:'time', header:'Fim da coleta', render:r => time(r.game.sampled_at) },
              { key:'count', header:'Pausas', align:'right', render:r => r.game.hitches },
              { key:'peak', header:'Pico', align:'right', render:r => ms(r.game.peak_ms) },
              { key:'cpu', header:'CPU', align:'right', render:r => pct(r.host.cpu_pct) },
              { key:'steal', header:'Steal', align:'right', render:r => pct(r.host.steal_pct) },
              { key:'online', header:'Online', align:'right', render:r => r.host.online },
            ]} />
        </SectionCard>
        <SectionCard title="Carga do agente" description={game ? 'Tempo acumulado em ' + format(game.window_s, ' s') : 'Sem medição recente'}>
          <Stack gap="xs">
            <Group justify="space-between"><Text size="sm" fw={600}>Total do agente</Text><strong>{ms(game?.agent_ms)}</strong></Group>
            <Group justify="space-between"><Text size="sm">Eventos e Dalinha</Text>{ms(game?.events_ms)}</Group>
            <Group justify="space-between"><Text size="sm">Mapa</Text>{ms(game?.map_ms)}</Group>
            <Text size="xs" c="dimmed">O total já inclui eventos e mapa.</Text>
            <details>
              <summary>Mods carregados ({game?.mods?.length ?? '—'})</summary>
              <Text size="xs" my="xs" c="dimmed">Inventário do servidor. Tempos individuais indisponíveis.</Text>
              <ul>{game?.mods?.map((m, i) => <li key={i}>{m}</li>)}</ul>
            </details>
          </Stack>
        </SectionCard>
        <SectionCard flush title="Jogadores" description="Latência de ida e volta e objetos em um raio de 30 m por jogador.">
          <DataTable aria-label="Jogadores e objetos próximos" rows={game?.players ?? []} rowKey={(_, i) => i} minWidth={510} maxHeight={220}
            empty={game && latest.online === 0 ? 'Nenhum jogador conectado.' : 'Medições individuais indisponíveis.'}
            columns={[
              { key:'name', header:'Personagem', render:p => p.name },
              { key:'ping', header:'Latência', align:'right', render:p => ms(p.latency_ms) },
              { key:'send', header:'Envio da VPS', align:'right', render:p => rate(p.send_bps) },
              { key:'recv', header:'Recepção', align:'right', render:p => rate(p.recv_bps) },
              { key:'nearby', header:'Objetos', align:'right', render:p => format(p.nearby) },
            ]} />
        </SectionCard>
        <SectionCard flush title="Salvamentos e backup">
          <Group justify="space-between" px="md" py="sm" gap="xs">
            <Text size="sm">Backup · {backup ? backupNames[backup.result] ?? backup.result : 'Sem registro'}</Text>
            {backup && <Text size="xs" c="dimmed">{dateTime(backup.finished_at)} · {ms(backup.duration_ms)}</Text>}
          </Group>
          <DataTable aria-label="Salvamentos do mundo" rows={saves} minWidth={320} rowKey={(_, i) => i} maxHeight={180}
            empty="Nenhum salvamento registrado."
            columns={[
              { key:'at', header:'Salvamento', render:s => dateTime(s.at) },
              { key:'prepare', header:'Preparo', align:'right', render:s => ms(s.prepare_ms) },
              { key:'duration', header:'Duração', align:'right', render:s => ms(s.duration_ms) },
            ]} />
        </SectionCard>
      </div>
    </Stack>
  )
}

export function PerformanceTab({ id }: { id: string }) {
  const report = useQuery({
    queryKey: ['instances', id, 'performance'],
    queryFn: ({ signal }) => api.get<Report>(`/instances/${id}/agent/performance`, undefined, signal),
    enabled: !!id,
    refetchInterval: 6000,
    staleTime: 0,
    gcTime: 0,
    retry: false,
  })
  if (report.isError) return (
    <Alert color="red" title="Não foi possível consultar o desempenho">
      <Button size="xs" variant="light" leftSection={<IconRefresh size={14} />} onClick={() => report.refetch()}>Tentar novamente</Button>
    </Alert>
  )
  if (!report.data) return <Center py="xl"><Loader aria-label="Consultando desempenho" /></Center>
  return <Diagnostics id={id} data={report.data} received={report.dataUpdatedAt} />
}
