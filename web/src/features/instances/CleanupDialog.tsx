import { useEffect, useState } from 'react'
import { Alert, Button, Center, Checkbox, Group, Loader, Modal, Stack, Text } from '@mantine/core'
import { useMutation } from '@tanstack/react-query'
import { IconBrush, IconRefresh } from '@tabler/icons-react'
import { api } from '../../api/client'
import type { AgentCommandRequest, AgentCommandResult, Schemas } from '../../api/types'
import { DataTable, SectionCard, StatusPill } from '../../ui'

type Report = Schemas['CleanupReport']
type Intent = 'cleanup_run' | 'cleanup_enable'
const names: Record<string, string> = {
  Wood: 'Madeira', Stone: 'Pedra', Resin: 'Resina', BoneFragments: 'Fragmentos de ossos',
}
const dateTime = new Intl.DateTimeFormat('pt-BR', { day:'2-digit', month:'2-digit', hour:'2-digit', minute:'2-digit', second:'2-digit' })
const stacks = (n: number) => n.toLocaleString('pt-BR') + (n === 1 ? ' pilha' : ' pilhas')

function Preview({ report, submit }: { report: Report; submit: (input: AgentCommandRequest) => void }) {
  const [intent, setIntent] = useState<Intent>()
  const [confirmed, setConfirmed] = useState(false)
  const expires = Date.parse(report.expires_at ?? '')
  const [expired, setExpired] = useState(() => !report.token || !(expires > Date.now()))
  useEffect(() => {
    if (expired) return
    const timer = setTimeout(() => setExpired(true), Math.max(0, expires - Date.now()))
    return () => clearTimeout(timer)
  }, [expired, expires])
  const manual = intent === 'cleanup_run'
  const eligible = report.eligible
  const units = report.items.reduce((sum, item) => sum + item.units, 0)
  const choose = (action?: Intent) => {
    setIntent(action)
    setConfirmed(false)
  }
  const apply = () => {
    if (!intent || !confirmed || !report.token || expired || !(expires > Date.now())) {
      setExpired(true)
      return
    }
    submit({ command: intent, target: report.token })
  }

  return (
    <Stack gap="md">
      <Group justify="space-between">
        <Text fw={600}>{report.world} · {stacks(report.observed)} em observação</Text>
        <Button size="xs" variant="default" leftSection={<IconRefresh size={14} />}
          onClick={() => submit({ command: 'cleanup_preview' })}>Atualizar prévia</Button>
      </Group>
      <Text size="sm" c="dimmed">
        Após o início do servidor, a primeira leitura pode levar até um minuto. Apenas madeira, pedra, resina e fragmentos de ossos soltos e sem mudanças há mais de 24 horas reais de observação.
        O servidor preserva itens a até 50 m de bases ou 100 m de jogadores e verifica as condições de novo antes da remoção.
      </Text>
      <SectionCard title={'Prévia · ' + stacks(eligible) + ' · ' + units.toLocaleString('pt-BR') + (units === 1 ? ' unidade' : ' unidades')}
        description={expired ? 'Atualize a prévia antes de remover itens ou ativar a rotina.' : 'Válida até ' + dateTime.format(expires) + ' · hora local'}
        flush>
        <DataTable aria-label="Pilhas selecionadas para limpeza" rows={report.items} rowKey={r => r.name} minWidth={340}
          empty="Nenhuma pilha atende às regras de limpeza."
          columns={[
            { key:'item', header:'Material', render:r => names[r.name] ?? r.name },
            { key:'stacks', header:'Pilhas', align:'right', render:r => r.stacks },
            { key:'units', header:'Unidades', align:'right', render:r => r.units },
          ]} />
      </SectionCard>
      {intent && !expired ? (
        <Alert color="blood" title={manual ? 'Remover ' + stacks(eligible) + ' de ' + report.world + '?' : 'Ativar a limpeza automática em ' + report.world + '?'}>
          <Stack gap="sm">
            <Text size="sm">
              {manual ? 'A remoção é permanente e se limita à prévia acima.' :
                'A cada 6 horas, com o servidor vazio, a rotina poderá excluir permanentemente até 100 pilhas por vez. Inclui itens futuros sem nova confirmação.'}
            </Text>
            <Checkbox checked={confirmed} onChange={e => setConfirmed(e.currentTarget.checked)}
              label={manual ? 'Revisei os itens e autorizo a remoção.' : 'Autorizo as próximas limpezas automáticas.'} />
            <Group justify="flex-end">
              <Button variant="default" size="xs" onClick={() => choose()}>Cancelar</Button>
              <Button color="red" size="xs" disabled={!confirmed} onClick={apply}>{manual ? 'Confirmar remoção' : 'Confirmar ativação'}</Button>
            </Group>
          </Stack>
        </Alert>
      ) : (
        <Group justify="space-between">
          <Group gap="xs">
            <StatusPill color={report.enabled ? 'moss' : 'gray'}>{report.enabled ? 'Automática ativa' : 'Automática desligada'}</StatusPill>
            <Text c="dimmed" size="xs">A cada 6 h · servidor vazio · até 100 pilhas</Text>
          </Group>
          <Group gap="xs">
            {report.enabled
              ? <Button size="xs" variant="default" onClick={() => submit({ command: 'cleanup_disable' })}>Desativar rotina</Button>
              : <Button size="xs" variant="default" disabled={expired} onClick={() => choose('cleanup_enable')}>Ativar rotina</Button>}
            <Button size="xs" disabled={expired || eligible < 1} onClick={() => choose('cleanup_run')}>Remover agora</Button>
          </Group>
        </Group>
      )}
      <SectionCard title="Histórico de limpeza" description="A confirmação pode levar alguns segundos. Atualize a prévia para conferir os resultados." flush>
        <DataTable aria-label="Histórico de limpeza" rows={report.history} rowKey={(_, i) => i} minWidth={510} maxHeight={160}
          empty="Nenhuma limpeza registrada."
          columns={[
            { key:'time', header:'Data e hora', render:r => dateTime.format(Date.parse(r.at)) },
            { key:'source', header:'Origem', render:r => r.source === 'auto' ? 'Automática' : 'Manual' },
            { key:'stacks', header:'Pilhas', align:'right', render:r => r.removed },
            { key:'units', header:'Unidades', align:'right', render:r => r.units },
            { key:'skipped', header:'Ignoradas', align:'right', render:r => r.skipped },
          ]} />
      </SectionCard>
    </Stack>
  )
}

// Each preview is a one-use authorization for a world and a specific batch.
// Never retry mutations on a timeout or resubmit when the tab regains focus.
export function CleanupDialog({ id, online }: { id: string; online: boolean }) {
  const [open, setOpen] = useState(false)
  const action = useMutation({
    retry: false,
    mutationFn: async (request: AgentCommandRequest) => {
      const result = await api.post<AgentCommandResult>(`/instances/${id}/agent/commands`, request)
      if (!result.ok) throw new Error(result.message || 'O servidor recusou o pedido.')
      const report = result.data as Report | undefined
      if (!report?.world || typeof report.enabled !== 'boolean' || !Array.isArray(report.items) ||
          !Array.isArray(report.history) || report.history.some(h => !Number.isFinite(Date.parse(h.at))) ||
          !Number.isInteger(report.eligible) || report.eligible < 0 || report.eligible > 100 ||
          report.items.reduce((sum, row) => sum + row.stacks, 0) !== report.eligible) {
        throw new Error('Não foi possível confirmar o estado da limpeza. Consulte uma nova prévia.')
      }
      return { report, message: request.command === 'cleanup_preview' ? '' : result.message }
    },
  })
  function preview() {
    setOpen(true)
    action.mutate({ command: 'cleanup_preview' })
  }
  return (
    <>
      <Button size="xs" variant="default" leftSection={<IconBrush size={15} />} disabled={!online || action.isPending}
        onClick={preview}>Limpeza inteligente</Button>
      <Modal size="xl" opened={open} title="Limpeza inteligente" onClose={() => { if (!action.isPending) setOpen(false) }}
        withCloseButton={!action.isPending} closeOnEscape={!action.isPending} closeOnClickOutside={!action.isPending}>
        <Stack gap="md">
          {action.isPending ? (
            <Center py="xl"><Group><Loader size="sm" /><Text size="sm">Consultando o servidor…</Text></Group></Center>
          ) : !online ? (
            <Alert color="straw">Agente desconectado ou com dados atrasados. Reabra a limpeza ao reconectar.</Alert>
          ) : action.isError ? (
            <Alert color="blood" title="Não foi possível confirmar a operação">
              <Stack gap="xs">
                <Text size="sm">{action.error.message}</Text>
                <Button size="xs" variant="default" onClick={preview}>Consultar nova prévia</Button>
              </Stack>
            </Alert>
          ) : action.data && (
            <>
              {action.data.message && <Alert color="moss">{action.data.message}</Alert>}
              <Preview key={action.submittedAt} report={action.data.report} submit={request => action.mutate(request)} />
            </>
          )}
        </Stack>
      </Modal>
    </>
  )
}
