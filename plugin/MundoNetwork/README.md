# MundoNetwork

Extensão do painel e plugin dedicado para Valheim 1.0.32, Steam, instância lab-vanilla.
O módulo conserva o agente e o gerenciador existentes, inclusive os eventos locais.
O diretório de dados é /var/lib/valheim/instances/lab-vanilla/network. O binário
do jogo precisa corresponder ao hash de Build.ps1 e ao MVID de MundoNetwork.cs.
O processo do jogo lê a configuração a cada dois segundos. Usuários logados
podem ver o painel, somente administradores podem gravar. O painel valida
a sessão com GET /api/v1/auth/me antes de cada consulta ou alteração.
A aba Rede fica no topo da navegação lateral. A revisão salva pode ficar
pendente quando o mundo estiver parado ou o plugin não confirmar a aplicação.

## v19 · MundoNetwork 1.2.0

As seções seguintes documentam também as versões anteriores. Na v19 valem estes limites.

- A fila examina até 512 candidatos por envio e conexão. Mantém nas posições originais
  os envios obrigatórios, objetos desconhecidos, jogadores, mudanças de dono pendentes
  após a prioridade contextual, terreno e sólidos. Ignora o esvaziamento final da fila.
  Reserva a primeira posição livre de cada quatro para espera de pelo menos 500 ms,
  duas para criaturas próximas (64 m) ou com dano em análise e a quarta para tráfego
  comum. Filas vazias cedem vagas. A espera mede presença contínua na seleção até a
  serialização, sem incluir tempo na Steam ou no cliente. Os contadores medem mudanças
  de posição. O histórico agrega máximos e contagens por janela de até dez segundos.
- Cada conexão reduz o teto em 1 KiB por amostra Steam com mais de 2 KiB pendentes
  ou espera superior a 35 ms. Recupera 512 B por amostra. O piso de 6 KiB preserva
  oportunidades nativas com ao menos 2 KiB livres. Sob pressão retorna à política nativa.
- Amostras por criatura aparecem apenas ao vivo, até 128 monitoradas e 32 exibidas.
  Trocas podem passar despercebidas entre leituras. Perfil de mods inclui também
  FixedUpdate e LateUpdate. Fica desligado por padrão.
- Com jogadores, a limpeza periódica espera abaixo de 6 GiB. De 6 até 8 GiB aguarda
  três minutos e uma janela tranquila. Aos 8 GiB o jogo pode limpar imediatamente.
- Balanceamento experimental desligado. Inclui Neck, Charred_Melee, Charred_Twitcher
  e Charred_Archer. Exige duas observações de posição estável, nenhum jogador em 12 m
  e as proteções da v18. O servidor não vê toda a atividade local.
- A pré-geração manual pode avaliar nove centros de zona ao redor das coordenadas
  indicadas, um por ciclo de dois segundos, restritos às Ashlands. Pausa com jogadores
  ou carga e ignora zonas já geradas. O modo de uma zona aceita qualquer bioma.
  A confirmação é permanente. Não há pedido automático na instalação.

## Controles anteriores

- A telemetria usa SteamGameServerNetworkingSockets. As leituras são do lado
  do servidor. Variação é a média exponencial da diferença absoluta de RTT
  entre amostras (peso 0,2). Dados ausentes do Steam aparecem como traço.
  O contador de objetos usa o conjunto próximo na montagem da lista nativa
  em intervalos de pelo menos cinco segundos. Pode ficar defasado em bloqueios.
- Frequência mostra oportunidades de envio por jogador e maior intervalo.
  Lotes contam chamadas de SendZDOs que enviaram dados. Uma chamada pode
  incluir vários objetos. Candidatos e adiados são máximos por janela, sem
  contar novas alterações que a fila cheia impediu de enumerar.
- Distribuição aproveita o frame de preparação do ciclo com pelo menos
  duas conexões. Continua percorrendo um jogador por frame em ordem circular.
  Um frame de 45 ms ou mais impede a antecipação nesse ciclo.
- Orçamento mantém o limite de transporte do jogo. A compensação adiciona
  até 4096 B de dados em trânsito aos 10240 B de referência somente com
  qualidade dos dois lados de pelo menos 98%, espera até 15 ms e até 2048 B
  pendentes. Não há compressão ou troca de protocolo.
- Prioridade permite trocas adjacentes nos primeiros 96 candidatos de mesma
  classe em caso de revisão de dono ou objeto prioritário próximo. Preserva
  objetos forçados, ainda desconhecidos e esperas de pelo menos 750 ms.
  Não altera a propriedade dos objetos nem a ordem dos RPCs de combate.
- Limpeza adia apenas a verificação periódica com jogadores conectados.
  Após três minutos, procura uma janela sem combate, pressão, save ou backup.
  Libera em cinco minutos, ao esvaziar, desativar ou atingir 8 GiB. Outras
  limpezas permanecem nativas. O pico medido nos 15 segundos seguintes
  inclui outras atividades e não indica sozinho o tempo bloqueado.

A proteção global evita a antecipação e o orçamento ampliado e pausa a priorização
na janela seguinte a um frame acima de 100 ms. A partir da versão 1.0.1,
espera acima de 35 ms, mais de 8 KiB pendentes ou qualidade abaixo de 95%
restringem o orçamento e a prioridade apenas da conexão afetada.
Sem leitura Steam, a conexão usa o orçamento nativo e o agendamento continua.
A amostra reutiliza a consulta do próprio jogo sem depender do tipo do socket
externo. O histórico registra o maior valor de fila por janela. Valores
anteriores à atualização consideravam somente a última leitura de cada conexão.
O modo nativo desliga os ajustes e as medições por jogador. Os hooks continuam
instalados para permitir reativação. Falha interna registrada suspende os ajustes
até nova revisão ou nova partida. O painel exibe falha ou ausência de sinal.

## Compilação e implantação

1. No Windows, executar Build.ps1 com -Managed apontando ao Managed do servidor,
   -Core ao diretório com BepInEx.dll e 0Harmony.dll, -WorldUid e -WorldName
   do mundo alvo. Requer csc do Framework 4, Go conforme go.mod e referências
   Mono originais. O identificador do mundo fica no build privado.
   Os testes de política e do serviço rodam no build. O teste adicional
   node panel/smoke.cjs usa Playwright e Chrome com respostas sintéticas.
2. Fazer uma cópia privada do mundo salvo. Instalar build/MundoNetwork.dll
   em server/BepInEx/plugins/Local-MundoNetwork. Criar network com dono
   valheim e permissão 0750. Apenas na instalação inicial copiar settings.json
   para essa pasta com dono valheim e modo 0600. Preservar revisões em upgrades.
3. Instalar build/network-panel em /usr/local/lib/mundonetwork/network-panel
   e a unidade em /etc/systemd/system. Executar systemctl daemon-reload e
   systemctl enable --now network-panel. A porta 18086 escuta só em loopback.
   Gerar o YAML substituindo @HOST@ pelo domínio do painel no template e
   instalar no diretório de rotas dinâmicas do Traefik. Requer serviço
   valheim, entrypoint websecure e resolver letsencrypt. O shell HTML público
   recebe o script na mesma origem. As APIs originais continuam no gerenciador.
   O serviço de contingência para o HTML é o painel original.
4. Antes de reiniciar apenas valheim@lab-vanilla, conferir o mundo esperado,
   status pronto, amostra recente, listas players e performance.players vazias.
   Se alguma verificação falhar, aguardar. Conferir o log, o status do agente
   e network/live.json. O horário deve avançar e a revisão deve coincidir.
   Uma resposta 401 sem sessão em /mundo-network/state é esperada.

## Validação e reversão

Comparar períodos da mesma duração, com jogadores e atividades equivalentes.
Começar com telemetria e frequência, habilitar uma mudança de cada vez.
Verificar coleta simultânea, transferências de baú, combate, parry, portal
e desconexão. Interromper a experiência se houver duplicação, perda,
dessincronização ou aumento persistente do atraso. O histórico mantém 24 horas, com máximas e contagens por janelas de 10 s,
separadas por revisão e número de jogadores. Gravação a cada 120 s. P95 e P99 usam os piores valores
por amostra com jogadores na revisão selecionada. São métricas de transporte,
não de latência de combate. Medir também os tempos das ações na partida.

Para suspender tudo, escolher Modo nativo e Salvar alterações. Em contingência,
substituir atomicamente settings.json com todos os booleanos falsos e uma
revisão maior. Para remover a extensão, retirar a rota dinâmica, desativar
network-panel, retirar a DLL do diretório de plugins e reiniciar o jogo
quando vazio. As configurações e o histórico ficam fora do Git. O repositório
contém os valores iniciais e o código, sem cookies, tokens ou dados do mundo.

## v18 · Servidor dedicado 1.0.32 e MundoNetwork 1.1.0

A extensão permanece no servidor. O painel administrativo usa a mesma sessão
e proteção de origem. O instalador deve preservar as configurações anteriores,
incrementar revision e habilitar smartSave para usar o adiamento limitado.
O jogo continua decidindo quando e como persistir um mundo. O adiamento de
até 45 s vale apenas para Game.UpdateSaving. O perfil de backup nativo é
detectado pelo cgroup da unidade systemd. Gravações manuais, de sono e
encerramento continuam nativas. Em horários de carga, o orçamento ampliado
fica suspenso por um segundo adicional após pressão na conexão.

CPU steal é medido pelo crescimento dos primeiros oito campos de /proc/stat.
Um pico descreve uma janela, sem atribuir causalidade a uma VM vizinha.
O custo de SaveWorld inclui preparação e possíveis esperas síncronas.
SaveWorldThread é cronometrado separadamente e pode se sobrepor ao primeiro.
A zona exibida é a SpawnZone mais demorada entre as concluídas no período.
O perfil opcional mede somente Update declarado diretamente por plugins
BepInEx compatíveis. Desligue-o após o diagnóstico. Os hooks instalados
param de coletar e permanecem até reiniciar.

O tempo de RPC inclui somente processamento no servidor. Para estimar o
atraso até observar uma redução de vida, a v18 acompanha até 128 criaturas
por até 5 s. Sobreposição, troca de dono, desaparecimento e expiração são
contabilizados separadamente. Vida ausente usa a primeira gravação explícita
como aproximação. Não há acesso aos golpes inteiramente locais.
Compare as mesmas rotas e equipamentos com os controles de transporte
desligados e depois ligados, mantendo telemetria e frequência. Registre
duas sessões com dois jogadores alternando quem chega primeiro.

### Experimentos desativados por padrão

- Balanceamento limitado a Neck selvagem sem saúde alterada registrada, sem
  alerta registrado, fora da janela de combate observada. Intervalo mínimo de
  30 s. Um candidato precisa estar a menos de 25 m, ser mais próximo e ter
  pelo menos cinco criaturas a menos. Não cobre chefes ou jogadores.
- A pré-geração usa o modo Ghost do jogo em uma única zona, sem jogadores,
  a pedido explícito de administrador. Use uma cópia restaurável. Uma zona
  já gerada é ignorada. Cancelar o pedido antes da execução salvando outra
  configuração. Remover a DLL não desfaz terreno persistido.
- Reversão de versão exige parar o jogo com save e o serviço network-panel,
  restaurar ambos os binários e os JSON anteriores e iniciar os serviços.
  Manter o mundo mais recente salvo. Não sobrescrever progresso com backups.
