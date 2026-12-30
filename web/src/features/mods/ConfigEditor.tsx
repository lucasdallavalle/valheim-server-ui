// BepInEx plugin config editor: .cfg files get a typed Form view (grouped by
// section, one input per entry) and a Raw view; .yml/.yaml/.json files are
// edited as raw text.
// See docs/ARCHITECTURE.md §12 for the on-disk format this mirrors.
import { useMemo, useRef, useState, type ReactNode } from 'react'
import {
  Accordion,
  ActionIcon,
  Alert,
  Badge,
  Box,
  Button,
  Code,
  Modal,
  Group,
  NumberInput,
  SegmentedControl,
  Select,
  Skeleton,
  Stack,
  Switch,
  Text,
  Textarea,
  TextInput,
  Tooltip,
} from '@mantine/core'
import { IconAlertTriangle, IconDeviceFloppy, IconFileText, IconRestore } from '@tabler/icons-react'
import { useAuth } from '../../auth/useAuth'
import { useLeaveGuard } from '../../lib/useUnsavedChanges'
import { ApiError } from '../../api/client'
import type { ConfigEntry } from '../../api/types'
import { LoadError, EmptyState, SectionCard } from '../../ui'
import { editorFiles, entryKey, isBooleanEntry, isClientSideSetting, isKeybindEntry, isNumericEntry, mundoCraftConfig } from './helpers'
import { useConfigFiles, useModConfig, useSaveModConfig } from './useModConfig'
import { useModsOverview } from './useMods'

type Mode = 'form' | 'raw'

const EMPTY_ENTRIES: ConfigEntry[] = []

function steamPolicy(fileName: string, entry: ConfigEntry) {
  return fileName.toLowerCase() === mundoCraftConfig && entry.section === 'Server' && entry.key === 'AllowSteamAchievements'
}

const steamLabel = 'Permitir conquistas da Steam'
const steamHelp = 'Requer EnfermeirosDoSus 1.5.0. Ative para permitir conquistas durante a sessão, sem alterar o personagem. Desative para manter a regra de cada jogador.'

export function ConfigEditor({ id, selected, select }: {
  id: string
  selected: string | null
  select: (name: string | null) => void
}) {
  const { hasRole } = useAuth()
  const overview = useModsOverview(id)
  const query = useConfigFiles(id)
  const files = query.data ?? []
  const canEdit = hasRole('operator')
  const labels = new Map<string, string>()
  for (const mod of overview.data?.mods ?? []) {
    for (const name of editorFiles(mod, files)) labels.set(name, mod.name)
  }
  if (!overview.data?.bepinex.installed) return null

  return (
    <SectionCard title="Configurações dos mods" actions={<Badge variant="light">{files.length} arquivos</Badge>}>
      {query.isError ? (
        <LoadError error={query.error} title="Não foi possível listar as configurações" onRetry={() => query.refetch()} />
      ) : query.isLoading ? <Skeleton height={48} /> : !files.length ? (
        <EmptyState icon={<IconFileText size={22} />} title="Nenhum arquivo disponível. Alguns mods só geram configurações após a primeira inicialização." />
      ) : (
        <Stack gap="xs">
          <Select searchable aria-label="Buscar mod ou arquivo" placeholder="Buscar mod ou arquivo de configuração"
            leftSection={<IconFileText size={16} />} nothingFoundMessage="Nenhum arquivo encontrado"
            value={selected} onChange={select} disabled={!canEdit}
            data={files.map(f => ({ value: f.name, label: labels.has(f.name) ? labels.get(f.name) + ' · ' + f.name : f.name }))} />
          <Text size="xs" c="dimmed">
            {canEdit ? 'Escolha um arquivo para editar. Alguns mods exigem reinício ou ajustes no perfil de cada jogador.' :
              'Apenas operadores e administradores podem abrir e editar configurações.'}
          </Text>
        </Stack>
      )}
      {canEdit && selected && <ConfigFileEditor key={selected} id={id} fileName={selected} onClose={() => select(null)} />}
    </SectionCard>
  )
}

function ConfigFileEditor({ id, fileName, onClose }: { id: string; fileName: string; onClose: () => void }) {
  const [search, setSearch] = useState('')
  const term = search.trim().toLowerCase()
  const fileQuery = useModConfig(id, fileName)
  const overview = useModsOverview(id)
  const save = useSaveModConfig(id, fileName)
  const [mode, setMode] = useState<Mode>('form')
  const [pending, setPending] = useState<Record<string, string>>({})
  const [rawDraft, setRawDraft] = useState<string | undefined>(undefined)
  const [rawError, setRawError] = useState<string | undefined>(undefined)
  const rawRef = useRef<HTMLTextAreaElement>(null)

  // A plain textarea has no line numbers, so when the server names a line
  // ("... line 62 ..."), select that line and scroll it into view.
  function revealLine(message: string | undefined) {
    const el = rawRef.current
    const m = message?.match(/line (\d+)/)
    if (!el || !m) return
    const lines = el.value.split('\n')
    const idx = Math.min(Math.max(Number(m[1]) - 1, 0), lines.length - 1)
    const start = lines.slice(0, idx).reduce((n, l) => n + l.length + 1, 0)
    el.focus()
    el.setSelectionRange(start, start + lines[idx].length)
    const lineHeight = Number.parseFloat(getComputedStyle(el).lineHeight) || 18
    el.scrollTop = Math.max(0, idx * lineHeight - el.clientHeight / 2)
  }
  const isCfg = fileQuery.data?.format === 'cfg'
  const effectiveMode: Mode = isCfg ? mode : 'raw'

  const entries = fileQuery.data?.entries ?? EMPTY_ENTRIES
  // Server-synced keys lead the file; client-side ("[Not Synced with
  // Server]") keys collapse into one group, since on a dedicated server they
  // are not pushed to players and may not take effect.
  const { serverSections, clientSections, clientCount } = useMemo(() => {
    const group = () => ({ order: [] as string[], by: new Map<string, ConfigEntry[]>() })
    const server = group()
    const client = group()
    const policy = entries.find(e => steamPolicy(fileName, e))
    const ordered = policy ? [policy, ...entries.filter(e => e !== policy)] : entries
    for (const e of ordered) {
      const steam = e === policy
      if (term && ![e.section, e.key, e.description, steam ? steamLabel : undefined].some(v => v?.toLowerCase().includes(term))) continue
      const g = isClientSideSetting(e) ? client : server
      if (!g.by.has(e.section)) {
        g.by.set(e.section, [])
        g.order.push(e.section)
      }
      g.by.get(e.section)!.push(e)
    }
    const shape = (g: ReturnType<typeof group>) =>
      g.order.map((section) => ({ section, entries: g.by.get(section)! }))
    const shapedClient = shape(client)
    return {
      serverSections: shape(server),
      clientSections: shapedClient,
      clientCount: shapedClient.reduce((n, sec) => n + sec.entries.length, 0),
    }
  }, [entries, term, fileName])

  const formDirty = Object.keys(pending).length > 0
  const rawDirty = rawDraft !== undefined && rawDraft !== fileQuery.data?.raw
  const dirty = effectiveMode === 'form' ? formDirty : rawDirty
  const readOnly = save.isPending
  useLeaveGuard(dirty)

  function setEntryValue(entry: ConfigEntry, value: string) {
    if (entry.value === value) return resetEntry(entry)
    setPending((prev) => ({ ...prev, [entryKey(entry.section, entry.key)]: value }))
  }

  function resetEntry(entry: ConfigEntry) {
    setPending((prev) => {
      const next = { ...prev }
      delete next[entryKey(entry.section, entry.key)]
      return next
    })
  }

  const renderEntry = (entry: ConfigEntry) => (
    <ConfigEntryField
      key={entryKey(entry.section, entry.key)}
      entry={entry}
      steam={steamPolicy(fileName, entry)}
      value={pending[entryKey(entry.section, entry.key)]}
      onChange={(v) => setEntryValue(entry, v)}
      onReset={() => setEntryValue(entry, entry.default_value ?? entry.value)}
      readOnly={readOnly}
    />
  )

  function handleSave() {
    if (effectiveMode === 'raw') {
      setRawError(undefined)
      save.mutate(
        { raw: rawDraft ?? fileQuery.data?.raw ?? '' },
        {
          onSuccess: () => setRawDraft(undefined),
          onError: (err) => {
            if (!(err instanceof ApiError)) return
            const message = err.fieldErrors().raw
            setRawError(message)
            revealLine(message)
          },
        },
      )
      return
    }
    const values = Object.entries(pending)
      .map(([key, value]) => {
        const [section, ...rest] = key.split('::')
        return { section, key: rest.join('::'), value }
      })
      .filter((v) => {
        const original = entries.find((e) => e.section === v.section && e.key === v.key)
        return original ? original.value !== v.value : true
      })
    if (values.length === 0) return
    save.mutate({ values }, { onSuccess: () => setPending({}) })
  }

  function close() {
    if (!save.isPending && (!dirty || window.confirm('Descartar alterações não salvas?'))) onClose()
  }
  return (
    <Modal opened onClose={close} title={fileName} size="xl" closeOnClickOutside={false}>
      {fileQuery.isError && !fileQuery.data ? (
        <LoadError title="Não foi possível abrir o arquivo" error={fileQuery.error} onRetry={() => fileQuery.refetch()} />
      ) : !fileQuery.data ? <Skeleton height={200} /> : (
      <Stack gap="sm">
        <Group justify="space-between" wrap="wrap" pos="sticky" top="var(--modal-header-height, 60px)" bg="var(--mantine-color-body)" py="xs" style={{ zIndex: 2 }}>
          {effectiveMode === 'form' && (
            <TextInput aria-label="Buscar ajuste" placeholder="Buscar seção ou ajuste" size="xs" flex={1}
              value={search} onChange={e => setSearch(e.currentTarget.value)} />
          )}
          {isCfg ? (
            <SegmentedControl
              size="xs"
              disabled={dirty || save.isPending}
              value={mode}
              onChange={(v) => setMode(v as Mode)}
              data={[
                { label: 'Formulário', value: 'form' },
                { label: 'Raw', value: 'raw' },
              ]}
            />
          ) : (
            <Badge size="xs" variant="light" color="gray">
              {fileQuery.data.format === 'yaml' ? 'YAML' : 'JSON'}
            </Badge>
          )}
          <Group gap="xs">
            {dirty && (
              <Badge color="straw" variant="light">
                Alterações pendentes
              </Badge>
            )}
            <Button
                size="xs"
                leftSection={<IconDeviceFloppy size={14} />}
                disabled={!dirty}
                loading={save.isPending}
                onClick={handleSave}
              >
                Salvar
              </Button>
          </Group>
        </Group>

        {fileName.toLowerCase() === 'randyknapp.mods.equipmentandquickslots.cfg' && (
          <Alert color="straw" title="EquipmentAndQuickSlotsPlus">
            Na versão 3.1.1, a proteção na morte também depende do perfil de cada jogador. Procure por Gravestone.
          </Alert>
        )}
        {overview.data?.pending_restart && (
          <Alert color="straw" icon={<IconAlertTriangle size={16} />} title="Reinício pendente">
            Reinicie o jogo pela aba Overview para aplicar as alterações pendentes.
          </Alert>
        )}

        {effectiveMode === 'raw' ? (
          <Stack gap="xs">
            {!isCfg && (
              <Text c="dimmed" size="sm">
                This file is edited as text. Comments and formatting are kept exactly as written; the syntax is
                checked when you save.
              </Text>
            )}
            <Textarea
              ref={rawRef}
              aria-label={isCfg ? 'Raw config' : `${fileName} contents`}
              value={rawDraft ?? fileQuery.data.raw}
              onChange={(e) => {
                setRawDraft(e.currentTarget.value)
                setRawError(undefined)
              }}
              error={rawError}
              autosize
              minRows={isCfg ? 10 : 16}
              maxRows={isCfg ? 30 : 40}
              spellCheck={false}
              disabled={readOnly}
              // Keep the text readable in the error state: only the border and
              // the message below turn red, not a whole file of YAML.
              styles={{
                input: {
                  fontFamily: 'var(--mantine-font-family-monospace)',
                  fontSize: 12,
                  color: 'var(--mantine-color-text)',
                },
              }}
            />
          </Stack>
        ) : serverSections.length === 0 && clientSections.length === 0 ? (
          <Text c="dimmed" size="sm">
            {term ? 'Nenhum ajuste encontrado.' : 'Use Raw para editar o conteúdo deste arquivo.'}
          </Text>
        ) : (
          <Accordion
            key={term}
            keepMounted={false}
            multiple
            defaultValue={
              entries.length > 150 && !term ? [] : serverSections.length > 0 ? serverSections.map((s) => s.section) : ['__client-side__']
            }
          >
            {serverSections.map(({ section, entries: sectionEntries }) => (
              <Accordion.Item key={section} value={section}>
                <Accordion.Control>
                  <Text size="sm" fw={500}>
                    {section || '(root)'}
                  </Text>
                </Accordion.Control>
                <Accordion.Panel>
                  <Stack gap="sm">{sectionEntries.map(renderEntry)}</Stack>
                </Accordion.Panel>
              </Accordion.Item>
            ))}

            {clientSections.length > 0 && (
              <Accordion.Item value="__client-side__">
                <Accordion.Control>
                  <Group gap="xs" wrap="nowrap">
                    <IconAlertTriangle
                      size={15}
                      color="var(--mantine-color-straw-6)"
                      style={{ flexShrink: 0 }}
                    />
                    <Text size="sm" fw={500}>
                      Client-side settings
                    </Text>
                    <Badge size="sm" variant="light" color="gray">
                      {clientCount}
                    </Badge>
                  </Group>
                </Accordion.Control>
                <Accordion.Panel>
                  <Stack gap="md">
                    <Alert color="straw" variant="light" icon={<IconAlertTriangle size={16} />}>
                      These keys are marked <Code>[Not Synced with Server]</Code>. On a dedicated server they
                      are not pushed to connected players and may have no effect; one-shot actions like presets
                      reset themselves to their default on the next restart. Edit them only if you also play
                      from this machine.
                    </Alert>
                    {clientSections.map(({ section, entries: sectionEntries }) => (
                      <Stack key={section} gap="xs">
                        <Text size="xs" fw={600} c="dimmed">
                          {section || '(root)'}
                        </Text>
                        {sectionEntries.map(renderEntry)}
                      </Stack>
                    ))}
                  </Stack>
                </Accordion.Panel>
              </Accordion.Item>
            )}
          </Accordion>
        )}
      </Stack>
      )}
    </Modal>
  )
}

function ConfigEntryField({
  entry,
  steam,
  value,
  onChange,
  onReset,
  readOnly,
}: {
  entry: ConfigEntry
  steam: boolean
  value: string | undefined
  onChange: (value: string) => void
  onReset: () => void
  readOnly: boolean
}) {
  const current = value ?? entry.value
  const canReset = entry.default_value !== undefined && current !== entry.default_value

  const hint = entry.default_value !== undefined ? `Default: ${entry.default_value}` : undefined
  const description = [entry.description, hint].filter(Boolean).join(' — ') || undefined

  let control: ReactNode
  if (isBooleanEntry(entry) || steam) {
    control = (
      <Switch
        label={steam ? steamLabel : entry.key}
        description={steam ? steamHelp : description}
        checked={current.toLowerCase() === 'true'}
        onChange={(e) => onChange(e.currentTarget.checked ? 'true' : 'false')}
        disabled={readOnly}
      />
    )
  } else if (!isKeybindEntry(entry) && entry.acceptable_values && entry.acceptable_values.length > 0) {
    // Mantine Select throws on duplicate option values; some mod cfgs list a
    // value more than once. Dedupe, and make sure the current value is always
    // selectable even if the mod dropped it from its acceptable list.
    const options = Array.from(new Set([...entry.acceptable_values, current].filter((v) => v !== '')))
    control = (
      <Select
        label={entry.key}
        description={description}
        data={options}
        value={current}
        onChange={(v) => onChange(v ?? entry.value)}
        disabled={readOnly}
        allowDeselect={false}
      />
    )
  } else if (isNumericEntry(entry)) {
    const min = entry.range?.min !== undefined && entry.range.min !== '' ? Number(entry.range.min) : undefined
    const max = entry.range?.max !== undefined && entry.range.max !== '' ? Number(entry.range.max) : undefined
    const num = Number(current)
    control = (
      <NumberInput
        label={entry.key}
        description={description}
        value={current === '' || Number.isNaN(num) ? '' : num}
        min={min}
        max={max}
        onChange={(v) => onChange(String(v))}
        disabled={readOnly}
      />
    )
  } else {
    control = (
      <TextInput
        label={entry.key}
        description={description}
        value={current}
        onChange={(e) => onChange(e.currentTarget.value)}
        disabled={readOnly}
      />
    )
  }

  return (
    <Group align="flex-end" wrap="nowrap" gap="xs">
      <Box style={{ flex: 1, minWidth: 0 }}>{control}</Box>
      {!readOnly && entry.default_value !== undefined && (
        <Tooltip label={`Reset to default (${entry.default_value})`}>
          <ActionIcon
            variant="subtle"
            aria-label={`Reset ${entry.key} to default`}
            disabled={!canReset}
            onClick={onReset}
          >
            <IconRestore size={16} />
          </ActionIcon>
        </Tooltip>
      )}
    </Group>
  )
}
