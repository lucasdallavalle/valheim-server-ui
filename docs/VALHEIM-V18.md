# Valheim · versão 18

A versão 18 reúne a linha de eventos 14 a 17, as correções do gerenciador e a extensão de rede 1.1.0 para o servidor dedicado 1.0.32. O gerenciador conserva sua própria versão. A extensão roda em processo separado.

## Componentes

- [Agente e painel](DALINHA.md) incluem eventos, chuva por bioma, ascensão, perdão, regras ao vivo, métricas, limpeza com prévia e configuração de mods. A detecção de queda considera falha explícita ou reinício automático. A instalação de referência usa Restart=on-failure.
- [WorldRulesPack](../plugin/WorldRulesPack/README.md) contém os modelos de MundoRules, MundoSkills e MundoFish. A opção de cliente SemPerdas é independente da v18. Não é necessária para as métricas.
- [MundoDeath](../plugin/MundoDeath/Build.ps1) aplica a taxa de perda de habilidade zerada no mundo selecionado. O registro de proteção de equipamento indica o estado lido da configuração do mod. Confirme o comportamento do mod também no cliente.
- [MundoNetwork](../plugin/MundoNetwork/README.md) contém a extensão do painel, o plugin, a configuração inicial e os modelos de serviço e roteamento. O controle de criaturas e a geração de uma zona são experimentais e ficam desligados por padrão. Não há geração automática de todo o mapa.

## Recuperação em outro host

1. Preserve externamente o save completo e suas versões, banco do gerenciador, configurações da instância, chaves e versões dos mods. Faça uma restauração isolada antes de substituir um ambiente em uso.
2. Compile o painel e o agente conforme [o guia do plugin](../plugin/README.md). O ZIP do agente deve corresponder ao código do painel. Reinstale dependências do jogo e mods de terceiros de fontes autorizadas.
3. Use os dados do mundo restaurado para compilar os plugins. No PowerShell, a partir da raiz, use referências locais do jogo e BepInEx e o SDK .NET com suporte ao projeto net472.

```powershell
./plugin/WorldRulesPack/Build.ps1 -Managed $managed -Core $core -WorldUid $uid -WorldName $name -Target server
./plugin/MundoDeath/Build.ps1 -Managed $managed -WorldUid $uid -WorldName $name
./plugin/MundoNetwork/Build.ps1 -Managed $managed -Core $core -WorldUid $uid -WorldName $name
```

4. Instale cada DLL em uma única subpasta de BepInEx/plugins. A saída de MundoDeath fica em plugin/MundoDeath/bin/Release/net472. Verifique os caminhos locais e a origem HTTPS da extensão de rede antes de instalar seus serviços. Não substitua configurações existentes pelos valores iniciais.
5. Confira o carregamento do mundo, o log do BepInEx, o estado do agente, o avanço da telemetria e um ciclo completo de gravação. Valide a partida com dois jogadores. Para reverter, restaure os binários e configurações anteriores preservando o progresso mais recente do mundo.

## Testes locais

Execute os projetos Cleanup.Tests, Performance.Tests e Dalinha.Tests com dotnet run --project plugin/NOME. Os builds de WorldRulesPack e MundoNetwork executam testes próprios. Execute go test ./plugin/MundoNetwork/panel e, em web, npm run typecheck. O teste Playwright em plugin/MundoNetwork/panel/smoke.cjs usa dados simulados e precisa de Chrome e do pacote Playwright acessível ao Node.

Os identificadores privados são parâmetros de compilação. Mantenha artefatos, históricos, senhas, configurações de jogadores, saves e backups fora do repositório.
