# EnfermeirosDoSus v26 · MundoCraftSync 1.5.1

## Conexão 1.5.1

No CCS 1.0.11, Fixed com RequireClients=false suprime o anúncio do cliente.
O modo Conditional envia a versão mesmo em perfis opcionais já existentes.
Com RequireClients=true o modo continua Fixed. O mínimo permanece 1.5.0.
Não é necessário reinstalar o servidor 1.5.0. Para validar, confira a versão
recebida pelo servidor antes de PeerInfo e os valores sincronizados no cliente.
Teste também um cliente ausente em servidor obrigatório e a conexão de um
perfil opcional a um servidor sem o plugin.

## Jogadores

Use o modpack 1.5.1 com dependências em um perfil novo ou instale manualmente.
No modo manual, importe MundoFeraDimais-v26.r2z e extraia o ZIP Cliente na raiz
do perfil. Quem já tem um perfil v22 funcional pode substituir somente a DLL.
Não combine as duas formas. Existe uma única DLL MundoCraftSync.dll por perfil.
É recomendável guardar o personagem antes da migração de um perfil antigo.

F8 encerra os efeitos da cena, libera a câmera e devolve o controle local.
A viagem e as consequências do julgamento continuam no servidor. Há sons,
escurecimento e movimento de câmera. O bloqueio termina antes da escolha entre
acariciar e atacar. Em caso de perda de comandos há limites de tempo independentes.

## Conquistas da Steam

Em Mods, abra Configurar no MundoCraftSync e salve **Permitir conquistas da Steam**.
A chave `[Server] AllowSteamAchievements` em `local.mundo.craftsync.cfg` começa desligada
em uma instalação limpa. A VPS relê o arquivo em alguns segundos. O valor só se aplica
depois da sincronização, com o jogador conectado à mesma sessão. Desligar a opção restaura
a regra individual do jogo. O personagem mantém sua preferência salva. A opção não
habilita comandos, não reduz a dificuldade exigida e não concede conquistas retroativas.
Feche e reabra a lista de conquistas para atualizar o aviso após uma mudança.

Teste a política com `csc /out:AchievementTests.exe AchievementSession26.cs AchievementTests.cs`
e execute AchievementTests.exe. Em jogo, confira com um personagem sem a preferência
individual ativa, desligue e religue a opção no painel e depois entre em um mundo local.

## Falas e efeitos

O agente v25 envia as falas identificadas pela conexão direta do jogador. Falas simultâneas
entram em uma fila curta. As cenas locais usam o mesmo formato. Os efeitos são sintetizados
no PC, sem dublagem. O encerramento da câmera preserva a última frase do retorno.
Visões mostra o segundo par aos 7 s e a transformação aos 15 s. A Vingança dura 28 s,
a Paternidade dura 20 s e o Observador avança mesmo quando o jogador fica parado.

## Servidor

Exige o painel e o agente com suporte aos 18 eventos, além do MundoCraftSync 1.5.0
no servidor e nos PCs. O identificador local.mundo.craftsync e o perfil de combate
continuam os mesmos. Preserve RequireClients, VanillaAdrenaline e as demais regras
da v23. Só aceite o pacote de cliente no diretório de plugins dos jogadores.
Os comandos EDS.Scene24 chegam pela conexão direta do servidor. O cliente cria
representações locais a partir de recursos já carregados. A cura vem do servidor.
O painel controla a lista de eventos e suas permissões. A configuração existente
com máscara 16383 precisa habilitar os quatro eventos novos na aba Eventos.
Instalações sem CSV de configuração usam os 18 eventos habilitados por padrão.

- Campanha de Vacinação exige Planícies e dura 18 segundos.
- Visões duram 24 segundos, exigem maldição e o sorteio automático começa em base.
- Atendimento de Emergência requer vida abaixo de 10%. A cura é limitada a metade
  da vida máxima. O sorteio de 30% requer combate recente e cinco segundos em segurança.
- Experiência de Quase Morte tem chance de 5% por morte ou agendamento individual
  de até 30 minutos na sessão. Não muda o tempo de renascimento.

## Verificação e empacotamento

Compile Build.ps1 como descrito abaixo com as referências Unity do Build.ps1.
Use csc /out:ClockTests.exe SceneClock24.cs SceneClockTests.cs e execute ClockTests.exe.
O script pack.py lê o modpack local 1.2.1 e o perfil v22 em release, usa a DLL
compilada nesta pasta e valida os três arquivos gerados. O modpack inclui só
a DLL de cliente, o ícone, a configuração de equipamentos e os metadados.
Os testes em servidor dedicado não cobrem a experiência visual em um PC.

## Histórico
# MundoCraftSync 1.2.0 — v23

Mantém o perfil MundoFeraDimais-v22.r2z. Para atualizar a v22, substitua apenas
a DLL do perfil pela do ZIP 1.2.0 e instale a mesma DLL no servidor.
Preserve o arquivo local.mundo.craftsync.cfg da v22 com RequireClients e
VanillaAdrenaline ativos. O primeiro início cria a seção [VanillaAdrenaline].
Use Build.ps1 e pack.py como indicado abaixo. Probe.dll é exclusivo para testes.

## Ajustar a adrenalina no servidor

Edite BepInEx/config/local.mundo.craftsync.cfg. Cada categoria tem chaves Primary
e Secondary, por exemplo SwordPrimary e SwordSecondary. Valores de 0 a 25.

| Categorias | Primário | Secundário |
| --- | --- | --- |
| Knife, Fist, Dual | 2 | 4 |
| Spear, Sword, Axe, Club | 3 | 5 |
| Greatsword, Battleaxe, Sledge | 4 | 6 |

SpearSecondary controla o arremesso. Para uma exceção individual, use
`Overrides = SwordIron:4:6;SpearFlint:3:7`. Cada entrada usa o identificador
interno, ganho primário e secundário. Para remover exceções, salve
`Overrides =` vazio. O servidor recarrega após duas leituras estáveis, a cada
dois segundos. A exigência de versão é avaliada na inicialização.
Armas do Armory continuam com os valores do próprio mod. Os filtros da v22
e ataques originalmente sem adrenalina permanecem fora desse ajuste.

## Base da v22
# MundoCraftSync 1.1.0 — v22

Valheim 1.0.32, Armory 1.39.1, ConditionalConfigSync 1.0.11 e CraftFromContainers 4.0.70.
Na v22, a pasta release contém o perfil e o ZIP usados na entrega. Para uma instalação nova,
importe o perfil r2z e extraia a pasta BepInEx do ZIP na raiz do perfil. No perfil
v21 basta substituir a DLL pelo ZIP. Mantenha uma única cópia da extensão.

## Regras

O servidor exige a versão 1.1.0 e controla 15 configurações dos baús, incluindo o
alcance de 50 m, e três opções de combate. A regeneração compartilhada do Armory
deve ficar em 1 para vida e Eitr. A extensão aplica +15% de vida à adaga da Queen
e +30% de Eitr ao arco, espadão, espada e espadas duplas enquanto equipados.
O Armory distribui os atributos de suas armas. A extensão ajusta a adrenalina
nos ataques locais das classes vanilla previstas. DropMoreLoot usa bloqueio
administrativo e ProperPortals mantém as quatro opções sob controle do servidor.

## Reproduzir e verificar

Execute nesta pasta. No Windows use ./Build.ps1 -Managed CAMINHO -ConditionalSync CAMINHO_DLL.
Managed deve reunir as referências do jogo, Unity, BepInEx e Harmony indicadas no script.
Use -Probe apenas na cópia isolada para testar os pacotes de administrador e jogador
e inspecionar os atributos carregados. Nunca distribua Probe.dll.
Execute python pack.py para reempacotar a DLL e reproduzir o perfil da entrega.

Para migrar da v21, use uma cópia descartável da árvore server/BepInEx/config.
Preserve os originais antes de começar. A cópia deve ter RequireClients ativo
e ContainerRange em 50. Execute python prepare.py uma única vez na cópia, sem -O.
O arquivo changes.json contém o valor anterior e o novo de cada chave.
Execute python check.py server/BepInEx/config CAMINHO_CONFIG_ANTIGA após carregar
a cópia com o plugin. A promoção inclui somente a DLL em plugins/Local-MundoCraftSync
e as configurações do Armory, DropMoreLoot, MundoCraftSync e SyncPolicy.
Para reverter, pare a instância, restaure os cinco originais com os hashes conferidos
e volte à extensão 1.0.0 nos clientes. Preserve as cópias de segurança fora do Git.
