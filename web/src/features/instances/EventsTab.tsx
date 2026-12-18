import { useState } from 'react'
import { Alert, Button, Select, Skeleton, Stack, Text } from '@mantine/core'
import {
  IconArrowBackUp, IconCloudStorm, IconFlame, IconHeart, IconMapPin,
  IconPlayerPlay, IconPlayerStop, IconPlugConnected, IconUser, IconUsers,
} from '@tabler/icons-react'
import type { AgentPlayer, Schemas } from '../../api/types'
import { useAuth } from '../../auth/useAuth'
import { EmptyState, LoadError, SectionCard, StatusPill } from '../../ui'
import { useAgentCommand, useDalinhaAgent } from '../agent/useAgent'
import { ForbiddenPage } from '../system'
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
  { phase: 'travelling', icon: IconMapPin, name: 'Chegada às pedras', description: 'Dois círculos recebem o jogador. A 3 m, 20 galinhas correm em sentido horário. A 6 m, 12 vikings carecas de bigode grosso dançam em sentido anti-horário com as velinhas da Hildir.' },
  { phase: 'ritual', icon: IconFlame, name: 'O anúncio', description: 'As galinhas pegam fogo uma a uma. Os vikings se ajoelham e o chão treme junto com a mensagem que anuncia Dalinha.' },
  { phase: 'ritual', icon: IconHeart, name: 'A escolha', description: 'Quando Dalinha se aproxima, o jogador tem 20 s para interagir e fazer carinho. “Dalinha perdoa você.” A dança recomeça com fogos. Atacar enquanto Dalinha estiver em cena, mesmo sem acertar, ou deixar o tempo acabar provoca a maldição. Um raio pode deixar o jogador com 1 HP. Os bigodudos fazem sinal de não. O ritual termina sem fogos.' },
  { phase: 'returning', icon: IconArrowBackUp, name: 'Retorno', description: 'Se sobreviver, o jogador volta ao ponto de partida. Com perdão, lê “Ninguém vai acreditar em você.” Com maldição, lê “Odin se envergonha de você, Dalinha jamais esquecerá”. Na próxima morte, aparece “Dalinha recebe sua vingança”.' },
]

const validToken = (value?: string): value is string => !!value && /^(?!0{32}$)[a-f0-9]{32}$/.test(value)

function playerOptions(players: AgentPlayer[]) {
  return players.map((player, index) => {
    const duplicate = players.some((other) => other !== player && other.name === player.name)
    const name = duplicate ? `${player.name} · ${player.host || player.character_id}` : player.name
    const token = player.dalinha_token
    const enabled = validToken(token) && !!player.name.trim()
    return {
      value: enabled ? token : `unavailable-${index}`,
      label: enabled ? name : `${name || 'Sem nome'} · indisponível`,
      disabled: !enabled,
    }
  })
}

export function EventsTab({ id }: { id: string }) {
  const { hasRole } = useAuth()
  const admin = hasRole('admin')
  const agent = useDalinhaAgent(admin ? id : '')
  const command = useAgentCommand(id)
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
  const options = playerOptions(status.players)
  const available = options.filter((option) => !option.disabled)
  const selected = available.some((option) => option.value === token)
    ? status.players.find((player) => player.dalinha_token === token)
    : undefined
  const tone = phase === 'failed' ? 'blood' : phase === 'completed' ? 'moss'
    : phase === 'recovery' ? 'straw' : active ? 'frost' : 'gray'

  return (
    <SectionCard
      title="A Ascensão de Dalinha"
      description="Evento de cerca de 2 minutos, executado no servidor. Os jogadores não precisam instalar nada."
      actions={<span role="status"><StatusPill color={tone} pulse={active}>{phases[phase]}</StatusPill></span>}
    >
      <div className={classes.layout}>
        <Stack gap="md" miw={0}>
          {phase !== 'idle' && (
            <Alert color={tone} title={target || phases[phase]}>
              {detail || phases[phase]}
            </Alert>
          )}
          {recovering && (
            <Text size="sm">Aguarde o jogador se reconectar e confirme o retorno antes de iniciar outro julgamento.</Text>
          )}
          {active || recovering ? (
            <Button
              variant="light" color={recovering ? 'straw' : 'blood'}
              leftSection={recovering ? <IconArrowBackUp size={16} /> : <IconPlayerStop size={16} />}
              disabled={!validToken(runId) || phase === 'returning'}
              loading={command.isPending}
              onClick={() => command.mutate({ command: 'dalinha_abort', target: runId })}
            >
              {recovering ? 'Tentar retorno seguro' : phase === 'returning' ? 'Retornando ao ponto de partida' : 'Abortar julgamento'}
            </Button>
          ) : status.players.length === 0 ? (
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
              {selected && (
                <Text size="sm" aria-live="polite">“{selected.name}, seu julgamento chegou.”</Text>
              )}
              <Button
                disabled={!selected}
                loading={command.isPending}
                leftSection={<IconPlayerPlay size={16} />}
                onClick={() => {
                  if (!selected?.dalinha_token) return
                  command.mutate({ command: 'dalinha', target: selected.dalinha_token }, {
                    onSuccess: (res) => { if (res.ok) setToken(null) },
                  })
                }}
              >
                Iniciar julgamento
              </Button>
            </>
          )}
          <Text size="sm" c="dimmed">
            O julgamento aguarda o fim do combate. Perigo em até 25 m reinicia a contagem. Andar por 10 s seguidos após o aviso pode provocar um raio para ficar com 1 HP. Perigo próximo pode impedir o raio. Dano simultâneo pode matar o personagem. O teleporte ocorre aos 31 s da preparação, mesmo em movimento. Outros jogadores próximos podem ver os efeitos.
          </Text>
        </Stack>
        <ol className={classes.scenes} aria-label="Roteiro">
          {scenes.map(({ phase: step, icon: Icon, name: title, description }) => (
            <li key={title} data-live={step === phase || undefined}>
              <Icon size={18} stroke={1.7} aria-hidden />
              <div>
                <Text size="sm" fw={600}>{title}</Text>
                <Text size="sm" c="dimmed">{description}</Text>
              </div>
            </li>
          ))}
        </ol>
      </div>
    </SectionCard>
  )
}
