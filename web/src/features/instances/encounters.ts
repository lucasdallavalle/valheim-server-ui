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
  ['vaccine', 'Campanha de Vacinação', 'Nas Planícies, 12 mosquitos cercam o jogador. O Enfermeiro Cláudio avança e recupera toda a vida do personagem.'],
  ['visions', 'A Esquizofrenia Viking', 'Só o jogador amaldiçoado vê as aparições. Primeiro vêm as galinhas e os cacarejos. No fim, os vikings próximos parecem galinhas.'],
  ['medic', 'Atendimento de Emergência', 'Com menos de 10% de vida, o jogador recebe a visita de dois bigodudos. Eles dão um atestado e curam o equivalente a 50% da vida máxima.'],
  ['afterlife', 'Experiência de Quase Morte', 'Ao morrer, o jogador encontra Odin e Dalinha antes de renascer normalmente. O agendamento vale por 30 minutos e expira se o jogador sair.'],
] as const

export const sceneDurations: Record<string, string> = {
  visions: '24 s', revenge: '28 s', chicks: '20 s',
  watcher: 'até 26 s', fenrir: 'até 21 s', rabbits: 'até 26 s',
}

const firstCinematic = encounters.findIndex(([id]) => id === 'vaccine')

export function supportedEncounters(cinematic: boolean) {
  return encounters.slice(0, cinematic ? encounters.length : firstCinematic)
}

export const fishingRegions = [
  {value: 'all', label: 'Todos os biomas', fish: 'Todas as 12 espécies'},
  {value: 'meadows', label: 'Prados', fish: 'Perch e Pike'},
  {value: 'forest', label: 'Floresta Negra', fish: 'Trollfish'},
  {value: 'swamp', label: 'Pântano', fish: 'Giant Herring'},
  {value: 'mountain', label: 'Montanhas', fish: 'Tetra'},
  {value: 'plains', label: 'Planícies', fish: 'Grouper'},
  {value: 'mistlands', label: 'Mistlands', fish: 'Anglerfish e Pufferfish'},
  {value: 'ashlands', label: 'Ashlands', fish: 'Magmafish'},
  {value: 'ocean', label: 'Oceano', fish: 'Tuna e Coral Cod'},
  {value: 'deepnorth', label: 'Norte Profundo', fish: 'Northern Salmon'},
]

export const limits = [[0, (1 << encounters.length) - 1], [0, 1], [1, 10], [0, 1], [0, 100], [1, 80], [15, 90], [1, 240], [1, 200], [15, 120], [0, 100], [0, 100]]

export function parseSettings(raw?: string) {
  if (!raw || !/^\d+(,\d+){7}(,\d+,\d+){0,2}$/.test(raw)) return null
  const values = raw.split(',').map(Number)
  return values.join(',') === raw && values.every((v, i) =>
    (v >= limits[i][0] && v <= limits[i][1]),
  ) ? values : null
}
