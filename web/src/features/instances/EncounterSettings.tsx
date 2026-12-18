import { useState } from 'react'
import { Alert, Button, Divider, Group, Modal, NumberInput, SimpleGrid, Stack, Switch, Text } from '@mantine/core'
import { IconSettings } from '@tabler/icons-react'
import { encounters, limits, parseSettings } from './encounters'

type Props = { settings: number[], saving: boolean, onSave: (csv: string, close: () => void) => void }

export function EncounterSettings({ settings, saving, onSave }: Props) {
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
            {encounters.map(([id, title], i) => (
              <Switch key={id} label={title} size="sm" checked={!!(Number(draft[0]) & (1 << i))}
                disabled={saving} onChange={() => edit(0, Number(draft[0]) ^ (1 << i))} />
            ))}
          </SimpleGrid>
          <Divider label="Obliterador" labelPosition="left" />
          <SimpleGrid cols={{ base: 1, sm: 2 }}>
            {field(2, 'Multiplicador de carvão comum')}
            <Switch label="Bônus por equipamentos e troféus" checked={draft[3] === 1} disabled={saving}
              onChange={(e) => edit(3, Number(e.currentTarget.checked))} />
          </SimpleGrid>
          <Divider label="Chuva de Peixes" labelPosition="left" />
          <Text size="sm" c="dimmed">A oferta define a chance básica de 10%, 25%, 50% ou 100%. Um multiplicador de 50% reduz cada chance à metade. O intervalo entre chuvas automáticas vale para todo o mundo.</Text>
          <SimpleGrid cols={{ base: 2, sm: 4 }}>
            {field(4, 'Multiplicador (%)')}
            {field(5, 'Peixes')}
            {field(6, 'Duração (s)')}
            {field(7, 'Intervalo (min)')}
          </SimpleGrid>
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
