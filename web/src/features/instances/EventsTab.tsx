import { useState } from 'react'
import { Alert, Button, Group, Select, Skeleton, Stack, Table, Text } from '@mantine/core'
import {
  IconArrowBackUp, IconCloudStorm, IconFlame, IconHeart, IconMapPin,
  IconPlayerPlay, IconPlayerStop, IconPlugConnected, IconUser, IconUsers,
} from '@tabler/icons-react'
import type { AgentPlayer, Schemas } from '../../api/types'
import { useAuth } from '../../auth/useAuth'
import { EmptyState, LoadError, SectionCard, StatusPill } from '../../ui'
import { useAgentCommand, useDalinhaAgent } from '../agent/useAgent'
import { ForbiddenPage } from '../system'
import { EncounterSettings } from './EncounterSettings'
import { fishingRegions, parseSettings, sceneDurations, supportedEncounters } from './encounters'
import classes from './EventsTab.module.css'

type Phase = Schemas['DalinhaStatus']['phase']
const phases: Record<Phase, string> = {
  idle: 'Aguardando convocação',
  preparing: 'Convocação',
  travelling: 'A caminho das pedras',
  ritual: 'Julgamento em curso',
  returning: 'Retorno em curso',
  completed: 'Julgamento concluído',
  aborted: 'Julgamento cancelado',
  failed: 'Falha no julgamento',
  recovery: 'Retorno pendente',
}

const scenes = [
  { phase: 'preparing', icon: IconCloudStorm, name: 'Convocação', description: 'A neblina fecha e a tempestade começa.' },
  { phase: 'travelling', icon: IconMapPin, name: 'Chegada às pedras', cinema: 'O movimento fica bloqueado por instantes enquanto a câmera gira e o personagem dança e se ajoelha.', description: 'Dois círculos recebem o jogador. A 3 m, 20 galinhas correm em sentido horário. A 6 m, 12 vikings carecas de bigode grosso dançam em sentido anti-horário com as velinhas da Hildir.' },
  { phase: 'ritual', icon: IconFlame, name: 'O anúncio', cinema: 'A câmera treme antes da chegada de Dalinha gigante.', description: 'As galinhas pegam fogo uma a uma. Os vikings se ajoelham e o chão treme junto com a mensagem que anuncia Dalinha.' },
  { phase: 'ritual', icon: IconHeart, name: 'A escolha', description: 'Quando Dalinha se aproxima, o jogador tem 20 s para interagir e fazer carinho. “Dalinha perdoa você.” O carinho revoga uma maldição anterior. A dança recomeça com fogos. Atacar enquanto Dalinha estiver em cena, mesmo sem acertar, ou deixar o tempo acabar provoca a maldição. Um raio pode deixar o jogador com 1 HP. Os bigodudos fazem sinal de não. O ritual termina sem fogos.' },
  { phase: 'returning', icon: IconArrowBackUp, name: 'Retorno', cinema: 'A tela escurece durante a viagem de volta.', description: 'Se sobreviver, o jogador volta ao ponto de partida. Com perdão, lê “Ninguém vai acreditar em você.” Com maldição, lê “Odin se envergonha de você, Dalinha jamais esquecerá”. Se a maldição continuar ativa, na próxima morte aparece “Dalinha recebe sua vingança”.' },
]

const validToken = (value?: string): value is string => !!value && /^(?!0{32}$)[a-f0-9]{32}$/.test(value)

function playerOptions(players: AgentPlayer[], afterlife: boolean) {
  return players.map((player, index) => {
    const duplicate = players.some((other) => other !== player && other.name === player.name)
    const name = duplicate ? `${player.name} · ${player.host || player.character_id}` : player.name
    const token = player.dalinha_token
    const enabled = validToken(token) && !!player.name.trim()
    return {
      value: enabled ? token : `unavailable-${index}`,
      label: enabled ? (afterlife && player.afterlife_armed ? name + ' · agendado' : name) : `${name || 'Sem nome'} · indisponível`,
      disabled: !enabled,
    }
  })
}

export function EventsTab({ id }: { id: string }) {
  const { hasRole } = useAuth()
  const admin = hasRole('admin')
  const agent = useDalinhaAgent(admin ? id : '')
  const command = useAgentCommand(id)
  const [biome, setBiome] = useState('all')
  const [choice, setChoice] = useState('dalinha')
  const [token, setToken] = useState<string | null>(null)

  if (!admin) return <ForbiddenPage required="admin" />
  if (agent.isLoading) return <Skeleton height={300} />
  if (agent.isError) {
    return <LoadError error={agent.error} title="Não foi possível consultar o evento" onRetry={() => agent.refetch()} />
  }

  const status = agent.data?.status
  const event = status?.dalinha
  const online = agent.data?.connected && status?.ready
  if (!online || !event || !Object.hasOwn(phases, event.phase)) {
    return (
      <EmptyState
        icon={<IconPlugConnected size={20} />}
        title={online ? 'Agente sem suporte à Dalinha' : 'Aguardando o mundo e o agente'}
        description={online
          ? 'Instale no servidor a versão do Valheim UI Agent que inclui o evento.'
          : 'O evento ficará disponível quando o mundo estiver carregado e o agente estiver conectado.'}
      />
    )
  }

  const { phase, run_id: runId, target_name: target, detail } = event
  const active = scenes.some((scene) => scene.phase === phase)
  const recovering = phase === 'recovery'
  const dialogue = (event.scene_version ?? 0) >= 25
  const cinematic = (event.scene_version ?? 0) >= 24
  const encounters = supportedEncounters(cinematic)
  const settings = parseSettings(event.settings)
  const badSettings = event.settings !== undefined && !settings
  const mask = settings?.[0] ?? (badSettings ? 0 : 1)
  const locked = active
  const supportedChoice = settings && encounters.some(([id]) => id === choice)
  const chosen = locked ? event.event || 'dalinha' : supportedChoice ? choice : 'dalinha'
  const index = encounters.findIndex(([key]) => key === chosen)
  const enabled = index >= 0 && !!(mask & (1 << index))
  const canChooseBiome = chosen === 'fish' && settings !== null && settings.length >= 10
  const region = fishingRegions.find((item) => item.value === biome)
  const dalinha = chosen === 'dalinha'
  const afterlife = chosen === 'afterlife'
  const cinematicScene = cinematic && (dalinha || ['vaccine', 'medic', 'visions', 'afterlife'].includes(chosen))
  const title = encounters[index]?.[1] ?? 'Evento em andamento'
  const recent = encounters.find(([key]) => key === event.event)?.[1]
  const statusText = event.event && event.event !== 'dalinha'
    ? ({ ...phases, preparing: 'Preparando evento', ritual: 'Evento em curso', completed: 'Evento concluído',
        aborted: 'Evento cancelado', failed: 'Falha no evento' })[phase]
    : phases[phase]
  const saving = command.isPending && command.variables?.command === 'encounter_config'
  const options = playerOptions(status.players, afterlife)
  const available = options.filter((option) => !option.disabled)
  const selected = available.some((option) => option.value === token)
    ? status.players.find((player) => player.dalinha_token === token)
    : undefined
  const tone = phase === 'failed' ? 'blood' : phase === 'completed' ? 'moss'
    : phase === 'recovery' ? 'straw' : active ? 'frost' : 'gray'

  return (
    <SectionCard
      title={title}
      description={dialogue
        ? (dalinha ? 'Julgamento de cerca de 2 minutos. ' : '') + 'Falas identificadas e efeitos sonoros no jogo. Requer EnfermeirosDoSus 1.4.0 ou posterior no PC do jogador.'
        : cinematicScene
        ? (dalinha ? 'Julgamento cinematográfico de cerca de 2 minutos. ' : '') + 'Requer EnfermeirosDoSus 1.3.0 no PC do jogador.'
        : dalinha ? 'Evento de cerca de 2 minutos, executado no servidor. Os jogadores não precisam instalar nada.'
        : 'Evento executado no servidor. Os jogadores não precisam instalar nada.'}
      actions={
        <Group gap="sm">
          <span role="status"><StatusPill color={tone} pulse={active}>{statusText}</StatusPill></span>
          {settings && !locked && <EncounterSettings key={event.scene_version} cinematic={cinematic} dialogue={dialogue} settings={settings} saving={command.isPending}
            onSave={(message, close) => command.mutate({ command: 'encounter_config', message }, {
              onSuccess: (res) => { if (res.ok) close() },
            })} />}
        </Group>
      }
    >
      <div className={classes.layout}>
        <Stack gap="md" miw={0}>
          {badSettings && <Alert color="blood">Configuração de eventos inválida. Verifique a versão do agente antes de iniciar.</Alert>}
          {settings && !locked && (
            <Select label="Evento" value={chosen} allowDeselect={false} disabled={command.isPending}
              data={encounters.map(([value, label], i) => ({
                value, label: mask & (1 << i) ? label : label + ' · desativado',
              }))}
              onChange={(value) => { if (value) setChoice(value) }}
            />
          )}
          {canChooseBiome && !locked && (
            <Select label="Bioma da chuva" data={fishingRegions} value={biome} allowDeselect={false}
              disabled={command.isPending} onChange={(value) => setBiome(value ?? 'all')} />
          )}
          {settings && !enabled && !locked && <Text size="sm" c="dimmed">Ative este evento em Configurar eventos para iniciá-lo.</Text>}
          {phase !== 'idle' && (
            <Alert color={tone} title={[recent, target].filter(Boolean).join(' · ') || statusText}>
              {detail || statusText}
            </Alert>
          )}
          {recovering && (
            <Text size="sm">A chuva e os demais eventos continuam disponíveis. Só uma nova viagem do personagem pendente precisa aguardar o retorno.</Text>
          )}
          {(active || recovering) && (
            <Button
              variant="light" color={recovering ? 'straw' : 'blood'}
              leftSection={recovering ? <IconArrowBackUp size={16} /> : <IconPlayerStop size={16} />}
              disabled={!validToken(runId) || phase === 'returning'}
              loading={command.isPending}
              onClick={() => command.mutate({ command: 'dalinha_abort', target: runId })}
            >
              {recovering ? 'Tentar retorno seguro' : phase === 'returning' ? 'Retornando ao ponto de partida' : dalinha ? 'Abortar julgamento' : 'Abortar evento'}
            </Button>
          )}
          {active ? null : status.players.length === 0 ? (
            <EmptyState compact icon={<IconUsers size={18} />} title="Nenhum jogador conectado" />
          ) : (
            <>
              <Select<string>
                label="Jogador"
                leftSection={<IconUser size={16} />}
                placeholder={available.length ? 'Selecione um personagem' : 'Nenhuma sessão disponível'}
                data={options}
                value={selected ? token : null}
                onChange={setToken}
                disabled={command.isPending || !available.length}
                description={available.length !== options.length
                  ? 'Aguarde o servidor confirmar a sessão dos personagens indisponíveis.'
                  : undefined}
              />
              {selected && afterlife && (
                <Text size="sm" aria-live="polite">
                  {selected.afterlife_armed
                    ? `O cancelamento vale apenas para ${selected.name} nesta sessão.`
                    : `A cena será reservada para a próxima morte de ${selected.name}.`}
                </Text>
              )}
              {selected && dalinha && (
                <Text size="sm" aria-live="polite">“{selected.name}, seu julgamento chegou.”</Text>
              )}
              <Button
                disabled={!selected || !enabled || saving}
                loading={command.isPending && !saving}
                leftSection={<IconPlayerPlay size={16} />}
                onClick={() => {
                  if (!selected?.dalinha_token || !enabled) return
                  command.mutate(dalinha
                    ? { command: 'dalinha', target: selected.dalinha_token }
                    : { command: 'encounter', target: selected.dalinha_token, message: canChooseBiome && biome !== 'all' ? 'fish:' + biome : chosen }, {
                    onSuccess: (res) => { if (res.ok) setToken(null) },
                  })
                }}
              >
                {dalinha ? 'Iniciar julgamento' : afterlife
                  ? selected?.afterlife_armed ? 'Cancelar agendamento' : 'Agendar para a próxima morte'
                  : 'Iniciar evento'}
              </Button>
            </>
          )}
          {cinematicScene && <Text size="sm">
            F8 libera a câmera e os controles e interrompe os efeitos locais. O evento no servidor continua.
          </Text>}
          {dalinha && <Text size="sm" c="dimmed">
            O julgamento aguarda o fim do combate. Perigo em até 25 m reinicia a contagem. Andar por 10 s seguidos após o aviso pode provocar um raio para ficar com 1 HP. Perigo próximo pode impedir o raio. Dano simultâneo pode matar o personagem. O teleporte ocorre aos 31 s da preparação, mesmo em movimento. Outros jogadores próximos podem ver os efeitos.
          </Text>}
        </Stack>
        {dalinha ? <ol className={classes.scenes} aria-label="Roteiro">
          {scenes.map(({ phase: step, icon: Icon, name: title, description, cinema }) => (
            <li key={title} data-live={step === phase || undefined}>
              <Icon size={18} stroke={1.7} aria-hidden />
              <div>
                <Text size="sm" fw={600}>{title}</Text>
                <Text size="sm" c="dimmed">{description}</Text>
                {cinematic && cinema && <Text size="sm" c="dimmed">{cinema}</Text>}
              </div>
            </li>
          ))}
        </ol> : (
          <Stack gap="sm" className={classes.scenes}>
            {dialogue && sceneDurations[chosen] && (
              <Text size="sm" fw={600}>Duração · {sceneDurations[chosen]}</Text>
            )}
            {afterlife && !locked && status.players.some((player) => player.afterlife_armed) && (
              <Text size="sm" fw={600}>
                Cena agendada para {status.players.filter((player) => player.afterlife_armed).map((player) => player.name).join(', ')}
              </Text>
            )}
            <Group gap="xs">
              <IconPlayerPlay size={18} aria-hidden />
              <Text fw={600} size="sm">{locked ? 'Em andamento' : afterlife ? 'Na próxima morte' : 'Início manual'}</Text>
            </Group>
            {canChooseBiome && !locked ? (
              <Stack gap={6}>
                <Text size="sm" fw={600}>{region?.fish} · {settings[5]} peixes em {settings[6]} s</Text>
                <Text size="sm">A chuva começa perto do jogador, mesmo fora do bioma escolhido. Recolha os peixes antes que a tempestade acabe.</Text>
                <Text size="sm" c="dimmed">No Obliterador, os pontos da oferta definem {settings.length === 12 ? 'a chance, ' : ''}a quantidade e a duração. Oferendas de vários biomas misturam espécies. Limites atuais de {settings[8]} peixes e {settings[9]} segundos.</Text>
                {settings.length === 12 && (
                  <Text size="sm" c="dimmed">Depois de vencer um chefe, a chuva pode começar perto do primeiro participante que acordar e se mover em segurança. Essa comemoração independe do intervalo do Obliterador.</Text>
                )}
              </Stack>
            ) : <Text size="sm">{locked && chosen === 'fish' ? 'Recolha os peixes antes que a tempestade acabe.' : encounters[index]?.[2]}</Text>}
            {!locked && (
              <Text size="sm" c="dimmed">
                {afterlife ? 'O agendamento manual dispensa o sorteio de 5% e vale para uma única morte.'
                  : chosen === 'medic' ? 'Após o combate há 30% de chance de atendimento. O início manual dispensa o sorteio, mas exige menos de 10% de vida e uma área segura.'
                  : chosen === 'visions' ? 'A maldição deve estar ativa e o jogador precisa estar fora de combate.'
                  : chosen === 'vaccine' ? 'O jogador deve estar nas Planícies e fora de combate. Os mosquitos são apenas visuais.'
                  : 'O início manual dispensa o sorteio e os requisitos de ativação automática. A proteção contra combate continua valendo.'}
              </Text>
            )}
          </Stack>
        )}
      </div>
      {dalinha && <DalinhaRoster rows={event.participants} />}
    </SectionCard>
  )
}

const verdicts = {
  cursed: ['Amaldiçoado', 'blood'],
  forgiven: ['Perdoado', 'moss'],
  avenged: ['Vingança cumprida', 'spirit'],
  unresolved: ['Sem veredito', 'gray'],
} as const

const recordedAt = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeStyle: 'short' })

function DalinhaRoster({ rows }: { rows: Schemas['DalinhaStatus']['participants'] }) {
  const names = new Map<string, number>()
  for (const row of rows ?? []) names.set(row.name, (names.get(row.name) ?? 0) + 1)
  return (
    <Stack gap="xs" mt="lg" pt="md" style={{ borderTop: '1px solid var(--vh-border)' }}>
      <Group gap="xs">
        <IconUsers size={17} aria-hidden />
        <Text fw={600} size="sm">Participantes da Ascensão</Text>
        {!!rows?.length && <Text size="xs" c="dimmed">{rows.length}</Text>}
      </Group>
      {!rows ? (
        <Text size="sm" c="dimmed">Atualize o agente do servidor para ver os vereditos.</Text>
      ) : !rows.length ? (
        <Text size="sm" c="dimmed">Nenhum participante registrado neste mundo.</Text>
      ) : (
        <Table.ScrollContainer minWidth={590} maxHeight={320}>
          <Table aria-label="Participantes da Ascensão" stickyHeader highlightOnHover verticalSpacing="xs">
            <Table.Thead>
              <Table.Tr>
                <Table.Th>Personagem</Table.Th>
                <Table.Th>Conexão</Table.Th>
                <Table.Th>Estado atual</Table.Th>
                <Table.Th>Atualizado em</Table.Th>
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {rows.map((row) => {
                const [label, tone] = verdicts[row.status] ?? verdicts.unresolved
                return (
                  <Table.Tr key={row.id}>
                    <Table.Td>{row.name}{(names.get(row.name) ?? 0) > 1 &&
                      <Text span c="dimmed" size="xs"> · {row.id.slice(0, 6)}</Text>}</Table.Td>
                    <Table.Td><Text size="sm" c={row.online ? undefined : 'dimmed'}>{row.online ? 'Online' : 'Offline'}</Text></Table.Td>
                    <Table.Td><StatusPill color={tone}>{label}</StatusPill></Table.Td>
                    <Table.Td>{recordedAt.format(row.updated * 1000)}</Table.Td>
                  </Table.Tr>
                )
              })}
            </Table.Tbody>
          </Table>
        </Table.ScrollContainer>
      )}
    </Stack>
  )
}
