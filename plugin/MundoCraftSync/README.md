# MundoCraftSync 1.1.0 — v22

Valheim 1.0.32, Armory 1.39.1, ConditionalConfigSync 1.0.11 e CraftFromContainers 4.0.70.
A pasta release contém o perfil e o ZIP usados na entrega. Para uma instalação nova,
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
