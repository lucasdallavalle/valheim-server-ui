/// <reference types="node" />
// Covers matchModConfigs (config file -> mod matching for the uninstall
// dialog). Run with:
//   node --experimental-strip-types --test web/src/features/mods/helpers.test.ts
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { editorFiles, matchModConfigs } from './helpers.ts'

const mod = { owner: 'Azumatt', name: 'AzuAutoStore' }

test('cfg and yml of the same mod both match', () => {
  const files = [{ name: 'Azumatt.AzuAutoStore.cfg' }, { name: 'Azumatt.AzuAutoStore.yml' }]
  assert.deepEqual(matchModConfigs(mod, files), ['Azumatt.AzuAutoStore.cfg', 'Azumatt.AzuAutoStore.yml'])
})

test('yaml and json extensions match', () => {
  const files = [{ name: 'Azumatt.AzuAutoStore.yaml' }, { name: 'AzuAutoStore.json' }]
  assert.deepEqual(matchModConfigs(mod, files), ['Azumatt.AzuAutoStore.yaml', 'AzuAutoStore.json'])
})

test('an unrelated file does not match', () => {
  assert.deepEqual(matchModConfigs(mod, [{ name: 'Other.Thing.yml' }, { name: 'Other.Thing.cfg' }]), [])
})

test('matching is case-insensitive', () => {
  assert.deepEqual(matchModConfigs(mod, [{ name: 'AZUMATT.AZUAUTOSTORE.YML' }]), ['AZUMATT.AZUAUTOSTORE.YML'])
})

test('config shortcuts resolve GUID aliases without broadening uninstall matches', () => {
  const mod = { owner: 'NooblyCrew', name: 'EquipmentAndQuickSlotsPlus' }
  const files = [{ name: 'randyknapp.mods.equipmentandquickslots.cfg' }, { name: 'other.slots.cfg' }]
  assert.deepEqual(editorFiles(mod, files), [files[0].name])
  assert.deepEqual(matchModConfigs(mod, files), [])
  assert.deepEqual(editorFiles({owner:'Balrond',name:'balrond_constructions'}, [{name:'balrond.astafaraios.BalrondConstructions.cfg'}]), ['balrond.astafaraios.BalrondConstructions.cfg'])
})

test('MundoCraftSync opens only its local configuration without changing uninstall candidates', () => {
  const mod = { owner: 'Local', name: 'MundoCraftSync' }
  const files = [{ name: 'local.mundo.craftsync.cfg' }, { name: 'other.craftsync.cfg' }]
  assert.deepEqual(editorFiles(mod, files), [files[0].name])
  assert.deepEqual(matchModConfigs(mod, files), [])
})
