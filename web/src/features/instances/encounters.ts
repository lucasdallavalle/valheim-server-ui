// The agent uses these indexes as bits in the enabled mask. Keep the wire order.
export const encounters = [
  ['dalinha', 'A Ascensão de Dalinha', 'Somente manual.'],
  ['revenge', 'Vingança de Dalinha', 'Galinhas seguem o jogador amaldiçoado e desaparecem ao som do trovão.'],
  ['fenrir', 'Saudade do Fenrir', 'Nas Montanhas, um Fenring espera junto à fogueira.'],
  ['trial', 'Tribunal dos Porcos', 'Nas pedras iniciais, 12 javalis e um troll de bastão julgam o jogador. Depois ele volta ao ponto de partida.'],
  ['party', 'Festa dos Bigodudos', 'Doze dançarinos seguem o jogador. Use /dance no chat do jogo para soltar fogos.'],
  ['watcher', 'Você está sendo observado', 'À noite, uma figura encapuzada observa o jogador.'],
  ['stranger', 'O Estranho', 'Após um abate, um encapuzado oferece o Tônico de Ratatosk.'],
  ['rabbits', 'A Multiplicação', 'As lebres se multiplicam ao redor do jogador.'],
  ['deer', 'A Floresta Está Julgando Você', 'Depois da caçada, os veados vêm observar o caçador.'],
  ['seal', 'A Foca Perdida', 'Uma foca perdida aparece perto do jogador.'],
  ['chicks', 'A Paternidade', 'Uma fila de pintinhos segue o jogador.'],
  ['bear', 'O Encontro', 'Um urso encontra os bigodudos.'],
  ['inspection', 'A Inspeção da Prefeitura', 'Uma comitiva de Dvergr aparece perto da base para a inspeção.'],
  ['fish', 'Chuva de Peixes', 'Uma oferenda generosa no Obliterador pode provocar uma tempestade com peixes que o jogador pode recolher.'],
] as const

export const limits = [[0, (1 << encounters.length) - 1], [0, 1], [1, 10], [0, 1], [0, 100], [1, 80], [15, 90], [1, 240]]

export function parseSettings(raw?: string) {
  if (!raw || !/^\d+(,\d+){7}$/.test(raw)) return null
  const values = raw.split(',').map(Number)
  return values.every((v, i) => v >= limits[i][0] && v <= limits[i][1]) ? values : null
}
