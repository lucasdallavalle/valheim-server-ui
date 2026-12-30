# A Ascensão de Dalinha

Pacote integrado para Linux amd64, baseado em Valheim Server UI 1.21.3, revisão dalinha-v25 com a extensão Dalinha e edição de regras ao vivo. Compilação contra Valheim l-1.0.32, build 27032955. O ambiente de referência usa BepInExPack 5.4.2360. A v26 mantém os eventos da v25 e usa MundoCraftSync 1.5.0 na VPS e nos PCs. Instale o [EnfermeirosDoSus 1.5.0](https://thunderstore.io/c/valheim/p/EnfermeirosDoSus/EnfermeirosDoSus/) no perfil de cada jogador. F8 libera os controles e a câmera. O servidor continua responsável pelo julgamento e pelo retorno. Outros mods do mundo continuam com os próprios requisitos.

## Conquistas na v26

Em **Mods → MundoCraftSync → Configurar**, salve **Permitir conquistas da Steam**.
A opção vale enquanto o personagem está conectado e sincronizado. Desligada, respeita
a preferência do personagem e as verificações normais do jogo. O agente de eventos
continua com `scene_version = 25`. Os detalhes estão no [guia do mod](../plugin/MundoCraftSync/README.md).

## Eventos

Em **Eventos**, escolha o encontro e a sessão do jogador e clique em **Iniciar evento**. Somente administradores veem os controles. **Configurar eventos** permite escolher quais ficam disponíveis, desligar os sorteios e ajustar o Obliterador e a chuva. Desativar um encontro impede novas execuções inclusive manuais. Para interromper uma execução em curso, use o botão de cancelamento. Uma instância executa um encontro por vez.

O disparo manual dispensa o sorteio. Vacinação, Visões e Atendimento mantêm os requisitos indicados na tabela. As proteções de combate continuam ativas. Só o Tribunal e a Ascensão levam o personagem às pedras e tentam devolvê-lo ao ponto registrado. A proteção de recuperação da viagem também vale para o Tribunal. Os outros encontros mantêm o jogador no lugar, livre para andar. Outros jogadores podem ver figuras e clima, e pegar recompensas.

O sorteio começa após 15 minutos de sessão, com 8% de chance a cada cinco minutos. Exige 30 segundos sem perigo num raio de 30 m. A pausa entre encontros sorteados é de 45 minutos por personagem e 24 horas para o mesmo encontro. Os intervalos ficam na memória do servidor. A chuva segue regras próprias. A Ascensão é sempre manual. O arquivo privado `BepInEx/config/valheimui-agent/encounters-<mundo>.csv` guarda as configurações. Inclua-o no backup junto aos registros da Dalinha.

| Encontro | Condição do sorteio e cena |
| --- | --- |
| Vingança de Dalinha | Personagem amaldiçoado. Em 28 segundos, as galinhas somem com um trovão sem consumir a maldição. |
| Saudade do Fenrir | Montanhas. Aproxime-se da fogueira. O Fenring fica inclinado, pois o modelo não oferece animação de sentar. |
| Tribunal dos Porcos | Doze javalis e um troll com bastão fazem o julgamento nas pedras. |
| Festa dos Bigodudos | Os dançarinos seguem o jogador. Use /dance em até 30 segundos. |
| Você está sendo observado | À noite, sem outro jogador a menos de 60 m. Aproxime-se da figura encapuzada. |
| O Estranho | Após abate atribuído ao jogador. O viajante deixa um Tônico de Ratatosk. |
| A Multiplicação | Aproxime-se das lebres para vê-las se multiplicar. |
| A Floresta Está Julgando Você | Após caçar um veado, outros veados aparecem. |
| A Foca Perdida | Montanhas ou Ashlands. |
| A Paternidade | Vinte pintinhos seguem o jogador por 20 segundos. |
| O Encontro | Um urso e dois bigodudos. |
| A Inspeção da Prefeitura | Perto de construções de jogadores. Três Dvergr fiscalizam a obra. |
| Chuva de Peixes | Obliterador, Forja de Potencial, vitória de grupo ou disparo manual. |
| Campanha de Vacinação | Planícies, 18 segundos. |
| Visões | Exige maldição. Dura 24 segundos. O sorteio automático requer uma base. |
| Atendimento de Emergência | Vida abaixo de 10%. A cura se limita à metade da vida máxima. |
| Experiência de Quase Morte | O disparo manual agenda a próxima morte por até 30 minutos na mesma sessão. |

As 18 cenas usam falas identificadas e efeitos locais. O Observador avança mesmo se o jogador ficar parado. Para conferir os roteiros sem abrir o jogo, execute `dotnet run --project plugin/EncounterChecks`. O teste usa o código das cenas com objetos simulados. A validação de som e imagem exige um cliente conectado.

O agente só atribui um abate quando recebe o estado de morte com um único atacante identificável. O abate habilita o sorteio por seis minutos. Abates compartilhados ou dados incompletos podem impedir esses encontros.

## Participantes da Ascensão

Em **Eventos**, escolha **A Ascensão de Dalinha**. A lista, visível apenas para administradores, mostra uma linha por personagem que chegou às pedras neste mundo, inclusive offline, com o último estado registrado. Personagens de mesmo nome recebem identificadores curtos na lista. A data indica quando o painel registrou o estado, inclusive na recuperação de marcas antigas.

- **Sem veredito** indica que o personagem chegou às pedras e ainda não recebeu uma decisão.
- **Amaldiçoado** mantém a vingança na próxima morte e a possibilidade de sorteio da Vingança de Dalinha.
- **Perdoado** remove a maldição e o aviso de vingança pendente quando o servidor aceita o carinho. Uma nova agressão pode renovar a maldição.
- **Vingança cumprida** indica que uma morte consumiu a maldição.

Uma nova convocação ou um cancelamento sem decisão preserva o último estado. A lista começa com esta versão. As marcas antigas de maldição e os avisos de vingança ainda pendentes são reconhecidos ao conectar o mesmo personagem. Não há como recuperar perdões antigos sem registro. Inclua a pasta privada `BepInEx/config/valheimui-agent/dalinha-players-<mundo>/` no backup junto aos arquivos de maldição.

## Oferendas a Thor

O carvão normal permanece no Obliterador. O agente tenta deixar a diferença ao lado da máquina depois que o inventário resultante confirma a conversão. O padrão multiplica o rendimento comum por cinco. Troféus comuns, raros e de chefes reconhecidos valem 5, 15 e 50. Equipamentos de bronze, ferro, prata, metal negro, Mistlands e Ashlands valem 15, 25, 40, 50, 75 e 100, conforme os materiais reconhecidos na receita. Cada melhoria acrescenta 25% do valor base com arredondamento para baixo. Para voltar ao rendimento original, selecione multiplicador 1 e desative o bônus especial.

Oferendas que incluam carvão, peixes ou recompensas marcadas pelo agente, inventários inconsistentes e valores acima de 5.000 ficam sem bônus. Aguarde a conversão perto da máquina sem abri-la imediatamente. Se a sincronização, a presença do jogador ou a autoria da operação não puder ser confirmada, o agente pode pular a recompensa.

A chance de chuva depende dos pontos oferecidos. O cálculo do carvão continua separado. A conversão nativa ainda precisa ser confirmada pelo inventário sincronizado. O agente registra os pontos e a chance base ajustada para as conversões reconhecidas. O intervalo padrão entre chuvas do Obliterador é de 30 minutos por mundo. O agente aguarda 30 segundos sem perigo por até dois minutos.

| Pontos | 1–10 | 11–25 | 26–50 | 51–75 | 76–100 | 101–150 | 151+ |
|---|---|---|---|---|---|---|---|
| Chance | 10% | 25% | 50% | 70% | 85% | 95% | 100% |

Equipamentos de níveis 1, 2, 3 e 4 multiplicam seus pontos por 1, 1,5, 2 e 3, com arredondamento para baixo por unidade. Uma espada de metal negro nível 4 rende 150 pontos, 95% de chance e, se sorteada, 50 peixes em 50 segundos.

O peso da oferta determina o tamanho da chuva sorteada. Cada unidade comum pesa 1 e cada material refinado reconhecido pesa 3. Troféus comuns, raros e de chefe pesam 5, 15 e 200. Equipamentos de bronze, ferro, prata, metal negro, Mistlands e Ashlands pesam respectivamente 20, 30, 40, 50, 75 e 100. Esses pesos independem do bônus de carvão.

| Peso total | Peixes | Segundos |
|---|---:|---:|
| 1–10 | 5 | 15 |
| 11–25 | 10 | 20 |
| 26–50 | 20 | 30 |
| 51–100 | 35 | 40 |
| 101–200 | 50 | 50 |
| 201–300 | 75 | 60 |
| 301–500 | 100 | 75 |
| 501–1000 | 150 | 90 |
| Acima de 1000 | 200 | 120 |

Os biomas recebem cotas proporcionais ao peso, arredondadas para peixes inteiros. Sem identificação pelo item ou pela receita, o agente usa Prados. Equipamentos de níveis 1 a 4 produzem peixes de qualidade 1–2, 1–3, 2–4 e 3–5, respectivamente. Troféus de chefe produzem qualidade 4–5. O efeito da tempestade cresce por faixa e depende do ambiente e do cliente. Acima de 1000 pontos aparece “THOR ACEITA SEU GRANDIOSO SACRIFÍCIO!”.

Em Eventos → Chuva de Peixes, selecione um bioma ou todos e escolha o jogador. O disparo manual usa 60 peixes em 40 segundos por padrão, mesmo fora do bioma selecionado. Em Configurar eventos, ajuste separadamente quantidade e duração manuais e os dois limites automáticos. Configurações antigas de oito campos recebem os limites de 200 peixes e 120 segundos. Atualize painel e agente juntos.

Para testar, escolha Mistlands em uma área segura e inicie o evento. Confira se caem apenas Anglerfish e Pufferfish. Recolha alguns e deixe outros no chão. Ao final ou cancelamento, os recolhidos devem permanecer no inventário e os demais devem desaparecer.

## Forja de Potencial e comemorações

Em Eventos → Configurar eventos, use zero para desabilitar cada origem. Os dois últimos campos do CSV são as chances de chefe e forja, em porcentagem. Arquivos de oito e dez campos continuam aceitos. O modo manual independe dos sorteios. Os eventos automáticos e a Chuva de Peixes precisam estar ativos para os três gatilhos.

A Forja de Potencial tem 50% de chance por sucesso observado. O agente verifica o efeito exclusivo, o dono e uma estação a até dez metros. O efeito não revela o equipamento. A chuva lendária dura 40 segundos e sorteia 35 peixes de qualidade 3 a 5 entre Tetra, Anglerfish, Pufferfish, Magmafish e Northern Salmon, independentemente do bioma. Cada espécie tem o mesmo peso. Aguarda 30 segundos sem perigo por até dois minutos. Apenas uma bênção fica pendente por personagem de cada vez.

Cada chefe reconhecido dá ao grupo uma chance única, de 100% por padrão. Após o sono do mundo, o agente aguarda o primeiro participante identificado sair da cama, andar pelo menos meio metro e passar cinco segundos sem perigo. A confirmação do fim do vídeo é local. A festa acontece perto do participante com trovão, fogos e peixes do bioma do chefe. Outros jogadores por perto podem recolher os peixes. A vitória pendente fica em memória por até seis horas ou até reiniciar o servidor. Falta de replicação dos atacantes ou do efeito pode impedir o reconhecimento.

| Chefe | Peixes | Segundos |
|---|---:|---:|
| Eikthyr | 30 | 30 |
| Ancião | 50 | 40 |
| Bonemass | 70 | 50 |
| Moder | 90 | 60 |
| Yagluth | 110 | 70 |
| Rainha | 150 | 90 |
| Fader | 200 | 120 |

## Desempenho

A aba Performance é exclusiva para administradores. O endpoint GET /api/v1/instances/{instanceId}/agent/performance fornece até 360 amostras em memória, normalmente uma a cada cinco segundos. O histórico reinicia com o painel. A janela de jogo termina no instante sampled_at e os percentuais de CPU usam o período entre leituras da VPS em /proc/stat. O primeiro ponto ainda não tem CPU. O agente mede intervalos entre atualizações da thread principal. Uma pausa significa um intervalo de pelo menos 100 ms. Isso inclui esperas do sistema, não mede o FPS dos clientes. O total do agente já inclui mapa e eventos. Mods externos são inventariados por nome e versão. Seus tempos individuais exigem uma análise isolada.

O painel mostra a latência e as taxas em bytes por segundo quando o transporte as fornece. A contagem em torno de cada personagem inclui objetos de rede num raio de 30 m. Só a amostra mais recente mantém os dados individuais e a lista de mods. Os eventos comuns da API não levam telemetria privada. As últimas linhas do log fornecem até 12 salvamentos. Duração total de gravação e tempo de preparação não devem ser somados como travamento. A rotina de backup da VPS publica seu último resultado em /run/infra-vps-valheim-native.json. Sem essa integração, o painel indica indisponibilidade.

O controle de exploração continua publicando mudanças em segundo plano. A imagem da névoa é codificada durante as consultas ao mapa e por até 30 segundos após a última visualização.

O mapa faz uma leitura inicial dos objetos. Depois, apenas uma consulta agenda a próxima leitura, com intervalo mínimo de 15 segundos. A primeira resposta pode conter o último resultado. A máscara de exploração é codificada sob demanda e a exploração continua salva. A busca por inimigos para sorteios comuns começa na janela de segurança anterior ao sorteio. Eventos ativos mantêm as verificações.

## Regras ao vivo

O painel envia mudanças de regras ao agente no mundo em execução. O agente solicita um salvamento. Outras mudanças ainda podem exigir reinício. O arquivo world-rules-in-save.json registra regras já aplicadas. Preserve o arquivo junto ao mundo correspondente. O pacote Eventos-Servidor-Linux-amd64-LiveRules-17.zip contém a versão integrada. Evite reinstalar o pacote anterior sem LiveRules.

## Instalação em uma cópia isolada

1. Verifique o arquivo SHA256SUMS com `sha256sum -c SHA256SUMS` na pasta extraída. Use uma instância de teste, mundo e personagens descartáveis e portas separadas. Não substitua o ambiente em uso.
2. Com a instância de teste e o painel de teste parados, preserve cópias do executável, do banco do painel, das configurações, do agente e do mundo. No layout nativo, o executável fica em `/var/lib/valheim/bin/valheim-ui`. Instale ali o executável de mesmo nome extraído de `valheim-ui_linux_amd64.tar.gz` com as permissões do anterior. O frontend e o agente estão embutidos.
3. Para um servidor com BepInEx e agente já configurados, extraia `plugins/ValheimUI.Agent.dll` de `valheim-ui-agent.zip` e substitua somente a DLL correspondente sob `server/BepInEx/plugins/` na cópia. Mantenha apenas uma cópia carregável e preserve o arquivo de configuração. Em instalação limpa, use o instalador de BepInEx e do agente do próprio painel. O número de versão base permanece 1.21.3. Verifique a aba Eventos e a ausência de aviso de agente incompatível.
4. Configure o [MundoCraftSync](../plugin/MundoCraftSync/README.md) na instância e nos clientes de teste. Use o script de build do agente com o argumento `1.21.3` para gerar a versão de distribuição. A compilação local padrão identifica o agente como `0.0.0`.
5. Inicie o painel e a instância de teste. Confirme o carregamento do agente no log e mantenha o intervalo de captura em 500 ms. Atualizações oficiais podem substituir a extensão. Para reverter, encerre o julgamento, confira a volta e restaure os arquivos anteriores com os serviços de teste parados. Não descarte um retorno pendente.

## Punição antes da viagem

Se houver perigo a até 25 m do jogador antes do teleporte, a convocação fica em espera e os efeitos do ritual param. O painel indica a espera e o administrador pode cancelar. Quando a área estiver livre, a preparação continua e o aviso de parada é repetido se necessário. O tempo de combate não conta para a punição. Se o combate voltar, a contagem de movimento reinicia. O raio por movimento só pode acontecer uma vez. A maldição nas pedras pode provocar um segundo raio, também uma única vez.

A partir de 20 s de preparação, o agente mede o movimento contínuo acima de 1 m/s. Após 5 s seguidos surge “Você ousa desafiar Odin?”. Aos 10 s seguidos, um único raio tenta deixar o jogador com 1 HP. A solicitação de dano individual usa a última vida conhecida menos 1. Dano simultâneo pode matar o personagem. A vida final depende do cliente e dos efeitos ativos. Parar zera a contagem de movimento. O teleporte independe da velocidade do personagem. O movimento durante a cena nas pedras não dispara o raio.

O raio exige vida conhecida acima de 1 HP, confirmação do dono do personagem e efeito visual disponível. O risco de PvP e modelos desconhecidos também podem manter o ritual em espera. Animais passivos, criaturas domesticadas e dvergar sem hostilidade não bloqueiam a contagem. Perigo nas pedras iniciais ainda pode impedir a viagem.

## Operação

Como administrador, abra a instância, selecione **Eventos**, escolha o personagem pelo nome e confira a prévia. O destino de volta é a posição imediatamente anterior à viagem. Se quiser a base, o personagem deve estar ali no instante da partida, em chão firme e sem perigo. Evite barcos, penhascos, combate e itens restritos a portais. A verificação usa sinais replicados de movimento, morte, vínculo e alerta de criaturas. O servidor não conhece todas as condições locais do jogador.

**Iniciar julgamento** dispara a neblina, a tempestade e a convocação personalizada. Aos 10 segundos, o jogador lê “Odin está descontente com suas ações.” Aos 15 segundos, aparece “[Nome], seu julgamento chegou.” Aos 18 segundos, aparece “Quem se mover mama o Bonemass.” Aos 31 segundos de preparação, o personagem pode viajar mesmo correndo, sem precisar ativar um poder de chefe ou cambalear. O agente verifica o perigo próximo ao personagem e nas pedras antes de salvar a origem e solicitar o teleporte. O personagem viaja até as pedras iniciais. Assim que a chegada é confirmada, 20 galinhas correm no sentido horário em um raio de 3 m. A 6 m, 12 réplicas de vikings carecas com bigode Handlebar castanho e Sparkler na mão dançam em sentido anti-horário. O jogador pode se mover. Se sair do raio de 14 m durante o ritual, o agente cancela o evento e tenta o retorno. Os emotes enviados ao personagem podem ser interrompidos.

Com os dois círculos em movimento, aparece “Você deve dançar para cumprir sua pena.” A fala faz parte do roteiro e a continuação independe de o jogador dançar. As chamas acendem em sequência. Os vikings se ajoelham e a mensagem “Dalinha se aproxima…” acompanha o tremor. Três segundos depois, Dalinha aparece a 4,5 m do centro e se aproxima até 1,8 m. Ao final da aproximação, o jogador tem 20 segundos para interagir com ela usando a ação de carinho. A contagem aparece no painel.

- Com carinho, Dalinha faz uma reverência, exibe corações e perdoa o jogador. A tempestade termina, os vikings voltam a dançar e sete foguetes são lançados. Após confirmar a volta, surge “Ninguém vai acreditar em você.”
- Enquanto Dalinha estiver em cena, qualquer ataque reconhecido do jogador escolhido tem prioridade sobre o carinho, mesmo sem acertar nada. O ataque ou o fim do prazo sem carinho aciona a maldição. Os 12 vikings param, viram-se para o jogador e fazem sinal de não. Não há novos fogos. O agente tenta aplicar um raio para deixar 1 HP, com a mesma verificação de segurança. Após seis segundos solicita a volta se o personagem estiver vivo. Após confirmar a volta, o jogador recebe “Odin se envergonha de você, Dalinha jamais esquecerá” em duas linhas. A morte mantém o renascimento normal.
- Na próxima morte registrada do personagem amaldiçoado nesse mundo, inclusive pelo raio, o servidor aguarda cerca de 2,5 segundos e envia “Dalinha recebe sua vingança” apenas a ele. Maldições repetidas não acumulam. Os arquivos privados `dalinha-*.curse` e `dalinha-*.revenge` na pasta de configuração do agente preservam a marca e o aviso pendente entre sessões. O agente remove o aviso após enviá-lo, sem confirmação de leitura pelo cliente.

O jogo não envia um comando de carinho exclusivo para Hen. O agente reconhece o efeito de rede fx_chicken_pet originado pelo cliente escolhido a até 60 cm da ave, com o personagem a até 5 m. A detecção depende da entrega desse efeito e pode falhar com latência ou se houver outra galinha muito próxima. O agente reconhece as animações de ataques primários e secundários das armas e dos punhos, incluindo combos, apenas na conexão e no personagem selecionados. Também aceita um acerto direto confirmado contra Dalinha. Não é necessário ativar o PvP. Cliques que o cliente não converte em ataque ou animações de mods desconhecidas podem não ser detectados.

**Abortar julgamento** interrompe os efeitos e solicita a volta se a viagem já começou. Só há um julgamento por instância. O retorno é registrado antes da ida em `BepInEx/config/valheimui-agent/dalinha-<mundo>.return`. O arquivo contém informações privadas. Proteja-o e não o publique. A recuperação automática exige o mesmo mundo, plataforma e personagem, perto das pedras, dentro de 15 minutos. Em caso de falha, confira a posição e use **Tentar retorno seguro** com o mesmo personagem nas pedras. O botão usa o registro salvo e não aceita coordenadas manuais. Se necessário, leve o personagem de volta à origem por meios normais e repita a confirmação. Morte detectada durante o ritual preserva o renascimento normal.

### Retornos independentes (v20)

Apenas um evento pode estar em execução. Um retorno pendente impede somente outra viagem da mesma combinação de conta e personagem. A chuva, a configuração e os demais encontros permanecem disponíveis. A aba Eventos oferece **Tentar retorno seguro** quando não há uma cena em andamento e prioriza uma pendência de personagem online. A confirmação exige que o personagem esteja nas pedras em segurança ou já tenha voltado à origem.

O primeiro registro usa o caminho antigo. Viagens adicionais usam o sufixo `.return.<id>`. Preserve todos os registros nos backups. Antes de voltar a uma versão antiga, resolva os retornos adicionais, pois ela só reconhece o caminho antigo. Os registros do agente com prefixo Thor indicam sorteio, espera, intervalo, expiração ou início da chuva. Oferendas já expiradas não são reproduzidas.

## Ambiente e validação

O servidor usa a sincronização nativa de ambiente de chefe e prioriza um evento compatível com os Prados, sem geradores de inimigos, com chuva e sem congelamento. O efeito pode mudar a cor, a música, os ícones de evento e o estado Molhado na área. Uma invasão real tem prioridade. Sem modelo compatível, permanecem os efeitos disponíveis de nuvem, trovão e neblina. A chuva e o tom do céu dependem do bioma e dos recursos do jogo. O clima natural pode continuar chuvoso depois da cena.

As aves e os dançarinos usam réplicas de rede temporárias e as chamas são partículas. Outros jogadores podem ver as figuras e encontrar colisões. O tamanho de até 8× depende de sincronização de escala pelo modelo Hen. Sem escala livre, o agente seleciona o maior tamanho permitido pelos níveis nativos. No servidor l-1.0.32 o nível 3 permite 1,2×. O último foguete usa amarelo quando o modelo branco não existe. Verifique os avisos Dalinha no log. O código não chama devcommands, não inicia uma invasão real e não modifica as opções de conquistas.

Antes de usar no mundo principal, teste com dois jogadores. Confira a cor, chuva, trovões, mensagens privadas, escala, corações, tremor, retorno e remoção das figuras. Repita com cancelamento, desconexão, morte e reinício. Compare o inventário, posição, construções e salvamento. As verificações automatizadas simulam a fronteira com o jogo e a API do navegador. Não houve prova visual dentro de uma partida real.

## Limpeza inteligente

Em **Performance → Limpeza inteligente**, administradores podem consultar a prévia por material e o histórico das últimas 30 execuções. A rotina inicia em observação. A cada 15 minutos, o agente procura pilhas de madeira, pedra, resina e fragmentos de ossos. Conta mais de 24 horas de relógio desde a primeira observação da mesma pilha, inclusive entre reinícios. Posição, dados do item e instante de criação identificam a pilha. Duplicatas ambíguas perdem a contagem.

A conferência exclui equipamentos, demais materiais, criaturas, peças, túmulos e itens personalizados. Protege até 50 m de estruturas identificadas e até 100 m de jogadores. Uma prévia vale por cinco minutos e outra a substitui. Confirme a remoção manual de até 100 pilhas ou ative separadamente a rotina automática, que só opera com o servidor vazio em intervalos de pelo menos seis horas. Cada pilha passa por nova conferência antes da remoção. Desligar a rotina interrompe o restante do lote automático. Consulte o histórico após alguns segundos. O agente guarda tempos, ativação e histórico por mundo em BepInEx/config/valheimui-agent/cleanup-<uid>/.

Para testar em mundo simulado, execute `dotnet run --project plugin/Cleanup.Tests -c Release`.

## Configurações dos mods

Na aba **Mods**, operadores e administradores podem buscar arquivos da pasta BepInEx/config pelo nome ou abrir **Configurar** em um mod associado. A associação por nome é aproximada. Confira o arquivo no título antes de salvar. Arquivos sem associação continuam disponíveis na busca. O formulário aceita busca por seção, chave e descrição. O modo Raw permite editar texto. Salve ou descarte as alterações antes de trocar de modo.

Salvar altera o arquivo do servidor. Respeite o aviso de reinício. Ajustes locais como a proteção de equipamentos do EquipmentAndQuickSlotsPlus 3.1.1 precisam ser conferidos também no perfil de cada jogador.
