import { useState } from 'react'
import { Alert, Button, Divider, Group, Modal, NumberInput, SimpleGrid, Stack, Switch, Text } from '@mantine/core'
import { IconSettings } from '@tabler/icons-react'
import { limits, parseSettings, supportedEncounters } from './encounters'

type Props = { cinematic: boolean, dialogue: boolean, settings: number[], saving: boolean, onSave: (csv: string, close: () => void) => void }

export function EncounterSettings({ cinematic, dialogue, settings, saving, onSave }: Props) {
  const [draft, setDraft] = useState<(number | string)[]>([])
  const [base, setBase] = useState('')
  const csv = draft.join(',')
  const changed = settings.join(',') !== base
  const close = () => setDraft([])
  function edit(index: number, value: number | string) {
    setDraft((prev) => prev.with(index, value))
  }
  function field(index: number, label: string) {
    const [min, max] = limits[index]
    return (
      <NumberInput
        label={label} description={`${min} a ${max}`} value={draft[index] ?? ''}
        min={min} max={max} allowDecimal={false} allowNegative={false} clampBehavior="none"
        disabled={saving} onChange={(value) => edit(index, value)}
        error={draft[index] === '' || Number(draft[index]) < min || Number(draft[index]) > max}
      />
    )
  }
  return (
    <>
      <Button size="xs" variant="default" leftSection={<IconSettings size={16} />} disabled={saving}
        onClick={() => { setBase(settings.join(',')); setDraft(settings) }}>
        Configurar eventos
      </Button>
      <Modal opened={draft.length > 0} onClose={() => { if (!saving) close() }} size="xl" title="Configurar eventos">
        <Stack gap="md">
          <Switch label="Eventos automáticos" description="Dalinha é sempre manual. Desativar um evento também impede o início manual."
            checked={draft[1] === 1} disabled={saving} onChange={(e) => edit(1, Number(e.currentTarget.checked))} />
          <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
            {supportedEncounters(cinematic).map(([id, title], i) => (
              <Switch key={id} label={title} size="sm" checked={!!(Number(draft[0]) & (1 << i))}
                disabled={saving} onChange={() => edit(0, Number(draft[0]) ^ (1 << i))} />
            ))}
          </SimpleGrid>
          {cinematic && <Text size="sm" c="dimmed">
            {dialogue
              ? 'Os 18 eventos usam EnfermeirosDoSus 1.4.0 ou posterior para exibir quem fala e tocar os efeitos sonoros. A opção de conquistas da Steam exige 1.5.0.'
              : 'As quatro cenas novas e o julgamento cinematográfico usam EnfermeirosDoSus 1.3.0.'}{' '}
            Desativar a Experiência de Quase Morte cancela os agendamentos.
          </Text>}
          <Divider label="Obliterador" labelPosition="left" />
          <SimpleGrid cols={{ base: 1, sm: 2 }}>
            {field(2, 'Multiplicador de carvão comum')}
            <Switch label="Bônus por equipamentos e troféus" checked={draft[3] === 1} disabled={saving}
              onChange={(e) => edit(3, Number(e.currentTarget.checked))} />
          </SimpleGrid>
          {settings.length === 12 ? (
            <>
              <Divider label="Chuva de Peixes · Obliterador" labelPosition="left" />
              <Text size="sm" c="dimmed">
                A pontuação da oferenda define a chance de chuva. O carvão é calculado à parte.
                O multiplicador de 50% reduz a chance pela metade. Use 0% para desativar a chuva de cada origem.
              </Text>
              <details>
                <Text component="summary" size="sm" fw={600} style={{ cursor: 'pointer' }}>Ver chances e pontos por melhoria</Text>
                <Text size="sm" mt="xs">1–10 pontos → 10% · 11–25 → 25% · 26–50 → 50% · 51–75 → 70% · 76–100 → 85% · 101–150 → 95% · 151 ou mais → 100%</Text>
                <Text size="sm" c="dimmed">Nos níveis 1 a 4, os equipamentos valem 1×, 1,5×, 2× e 3× os pontos originais. Uma espada de metal negro no nível 4 vale 150 pontos, com 95% de chance básica.</Text>
              </details>
              <SimpleGrid cols={{ base: 2, sm: 4 }}>
                {field(4, 'Multiplicador (%)')}
                {field(7, 'Intervalo (min)')}
                {field(8, 'Máximo de peixes')}
                {field(9, 'Tempo máximo (s)')}
              </SimpleGrid>
              <Divider label="Chuva de Peixes · Outras fontes" labelPosition="left" />
              <Text size="sm" c="dimmed">Após a vitória, a chuva aguarda o despertar, o primeiro movimento de um participante e 5 s sem perigo. Cada bênção bem-sucedida na Forja de Potencial pode render uma chuva lendária com 35 peixes raros de qualidade 3 a 5 em 40 s.</Text>
              <SimpleGrid cols={{ base: 1, sm: 2 }}>
                {field(10, 'Chance após vencer um chefe (%)')}
                {field(11, 'Chance por bênção de equipamento (%)')}
              </SimpleGrid>
              <Divider label="Chuva de Peixes · Início manual" labelPosition="left" />
              <SimpleGrid cols={2}>
                {field(5, 'Peixes')}
                {field(6, 'Duração (s)')}
              </SimpleGrid>
            </>
          ) : (
            <>
              <Divider label="Chuva de Peixes" labelPosition="left" />
              <Text size="sm" c="dimmed">A oferta define a chance básica de 10%, 25%, 50% ou 100%. Um multiplicador de 50% reduz cada chance à metade. O intervalo entre chuvas automáticas vale para todo o mundo.</Text>
              <SimpleGrid cols={{ base: 2, sm: 4 }}>
                {field(4, 'Multiplicador (%)')}
                {field(5, 'Peixes')}
                {field(6, 'Duração (s)')}
                {field(7, 'Intervalo (min)')}
              </SimpleGrid>
              {settings.length === 10 && (
                <>
                  <Text size="sm" c="dimmed">Peixes e duração acima valem para o início manual. As chuvas por oferenda variam de acordo com o peso dos itens, até os limites abaixo.</Text>
                  <SimpleGrid cols={{ base: 1, sm: 2 }}>
                    {field(8, 'Máximo de peixes por oferenda')}
                    {field(9, 'Tempo máximo por oferenda (s)')}
                  </SimpleGrid>
                </>
              )}
            </>
          )}
          {changed && <Alert color="straw">As regras mudaram no servidor. Feche e abra novamente para revisar os novos valores.</Alert>}
          <Group justify="flex-end">
            <Button variant="default" disabled={saving} onClick={close}>Cancelar</Button>
            <Button loading={saving} disabled={changed || csv === base || !parseSettings(csv)}
              onClick={() => onSave(csv, close)}>Salvar configurações</Button>
          </Group>
        </Stack>
      </Modal>
    </>
  )
}
