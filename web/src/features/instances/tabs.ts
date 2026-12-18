import {
  IconAdjustments,
  IconArchive,
  IconCalendar,
  IconFlame,
  IconLayoutDashboard,
  IconMap2,
  IconPuzzle,
  IconSkull,
  IconTerminal2,
  IconUsers,
  IconWorld,
} from '@tabler/icons-react'

const INSTANCE_TABS = [
  'overview',
  'console',
  'map',
  'survival',
  'config',
  'players',
  'events',
  'worlds',
  'backups',
  'mods',
  'schedules',
] as const
export type InstanceTab = (typeof INSTANCE_TABS)[number]

export function instanceTabs(isAdmin: boolean): readonly InstanceTab[] {
  return isAdmin ? INSTANCE_TABS : INSTANCE_TABS.filter((tab) => tab !== 'events')
}

export function isInstanceTab(t: string): t is InstanceTab {
  return (INSTANCE_TABS as readonly string[]).includes(t)
}

export const INSTANCE_TAB_LABELS: Record<InstanceTab, string> = {
  overview: 'Overview',
  console: 'Console',
  map: 'Map',
  survival: 'Survival',
  config: 'Config',
  players: 'Players',
  events: 'Eventos',
  worlds: 'Worlds',
  backups: 'Backups',
  mods: 'Mods',
  schedules: 'Schedules',
}

export const INSTANCE_TAB_ICONS: Record<InstanceTab, typeof IconLayoutDashboard> = {
  overview: IconLayoutDashboard,
  console: IconTerminal2,
  map: IconMap2,
  survival: IconSkull,
  config: IconAdjustments,
  players: IconUsers,
  events: IconFlame,
  worlds: IconWorld,
  backups: IconArchive,
  mods: IconPuzzle,
  schedules: IconCalendar,
}
