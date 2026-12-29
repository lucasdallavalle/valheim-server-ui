# Regras de mundo e habilidades

Plugins BepInEx independentes do painel. O nome e o UID do mundo entram na compilação. Apenas os modelos e os testes usam Git. Não publique a pasta de saída, saves, chaves, DLLs de terceiros ou arquivos de configuração da instância.

## Compilação no Windows

Use PowerShell com o compilador do .NET Framework 4 e as bibliotecas das versões de Valheim e BepInEx em uso. Execute dentro desta pasta com os caminhos e identificadores locais.

```powershell
.\Build.ps1 -Target server -Managed $serverManaged -Core $serverCore -WorldUid $uid -WorldName $name
.\Build.ps1 -Target client -Managed $clientManaged -Core $clientCore -WorldUid $uid -WorldName $name
```

Managed aponta para valheim_server_Data/Managed ou valheim_Data/Managed. Core aponta para BepInEx/core. O script usa um mundo fictício para testar a normalização, o limite de aplicação dos plugins e a aplicação única da taxa de XP. Depois gera as DLLs em build/server ou build/client. Os testes simulam APIs do jogo e não iniciam uma partida.

## Servidor

Faça backup do mundo e verifique se a instância está vazia antes de reiniciar. Instale MundoRules.dll e MundoSkills.dll em subpastas separadas de BepInEx/plugins no servidor dedicado. Não substitua o agente do painel. Não há necessidade de instalar esses plugins nos clientes.

- MundoRules atua antes de ZoneSystem.SetStartingGlobalKeys. O jogo reaplica o último resumo de preset após ler os valores individuais. A remoção de uma só ocorrência no modo ao vivo pode deixar outras cópias. A migração remove o lote histórico de 42 resumos antigos somente quando os quatro valores explícitos posteriores correspondem a Difícil. Fora dessa assinatura, mantém o último resumo entre duplicatas. Um preset único é preservado. A correção não força uma dificuldade nem sincroniza outras divergências do painel.
- MundoSkills ajusta SkillGainRate para 500 (5x) e EnemyLevelUpRate para 150 (1,5x a taxa básica), depois que o mundo está pronto. Modificadores personalizados podem afetar conquistas.
- Após iniciar, confira no LogOutput.log o número de entradas removidas e os valores effective=5 e enemyLevelUp=1.5. Confira no agente o mundo, os modificadores e as chaves de progresso. Solicite um save e confira a conclusão da etapa 5/5 e os metadados FWL2. No próximo carregamento, sem novas duplicações, o número removido deve ser zero.

## Cliente opcional

SemPerdas.dll pertence apenas ao perfil BepInEx do jogador. Protege habilidades e inventário no mundo selecionado. Requer instalação em cada cliente que desejar essa proteção. Não muda a penalidade global. Não foi validado com uma morte real.

## Reversão

Com a instância parada, remova apenas os plugins correspondentes. As chaves já salvas persistem. Para reverter o XP, restaure a taxa anterior pelo mecanismo de regras do mundo. Caso precise restaurar o backup, preserve primeiro uma cópia do estado mais recente e considere a perda de progresso posterior ao backup.

## Perfil de referência

O mundo salvo é a fonte das regras aplicadas na inicialização. O arquivo profile.json registra a configuração escolhida para conferência. Ele não sobrescreve mudanças futuras do administrador. Combate Normal usa 100% de dano dos jogadores e inimigos, velocidade e tamanho dos inimigos. Essas três chaves ausentes equivalem a 100%. A taxa de aumento de nível dos inimigos é 150% da base. O plugin reaplica a taxa personalizada na inicialização. Uma troca de dificuldade durante a partida pode substituir essa taxa até a próxima inicialização. O XP é 500% e os recursos são 300%. Nenhum valor de dificuldade deve ser reaplicado por um preset antigo ou por argumentos de inicialização.

Para verificar os seis valores sem alterar o mundo, execute `python3 verify_profile.py /caminho/para/_main.NUMERO.fwl2` no diretório deste pacote, apontando para os metadados da gravação atual. O verificador exige formato 42 e rejeita presets residuais e taxas duplicadas. Depois de iniciar, compare também os modificadores efetivos em /v1/status com o perfil.

## Chuva de peixes do Thor

MundoFish.dll é opcional e exclusivo do servidor dedicado. Depende da versão personalizada do Valheim UI Agent que contém ValheimUI.Agent.ThorFish e a lista de identificadores spawned. Instale em BepInEx/plugins/Local-MundoFish. Verifique a mensagem "ThorFish delivery hook ready." depois de reiniciar. Remover somente essa DLL e reiniciar desfaz a intervenção.

Ao terminar cada chamada de Render, o plugin transfere apenas os novos peixes temporários ainda sob controle do servidor para o participante pronto mais próximo que simula a área. Também solicita o envio imediato dessas entidades. Não cria novos itens nem altera a oferta, as chances, o tempo ou a limpeza original. Objetos temporários sem jogador próximo continuam sujeitos à limpeza do jogo. A proteção depende do contrato interno do agente. Revalide o método e o campo ao atualizar o agente.

O teste sintético confere seleção do dono, ausência de jogadores, escopo de mundo e exclusão de entidades antigas e persistentes. Para validar em partida, observe a próxima chuva e consulte o resumo ThorFish no LogOutput.log. tracked indica entidades registradas, queued conta as solicitações de envio, skipped indica transferências ignoradas e presentBeforeCleanup conta objetos ainda válidos antes da limpeza. Esses números sozinhos não confirmam renderização ou coleta no cliente.

### Quantidade e espécies na versão 1.3.0

Até 20 peixes inclusive, o sorteio preserva quantidades, qualidades e espécies já liberadas. Acima de 20, a chuva gera exatamente 20 peixes da lista lendária. Exemplos incluem 10 → 10 originais, 20 → 20 originais, 21 → 20 raros e 200 → 20 raros. A regra vale para oferendas, forja, chefes e acionamentos manuais. O painel ainda mostra os valores de entrada do agente.

Somente acima do teto, durante a criação de ThorFish, o plugin usa temporariamente a seleção lendária de FishRain.Draw e restaura o plano depois do sorteio. O agente atual usa Fish4_cave, Fish9, Fish12, Fish11 e Fish10, com qualidade sorteada de 3 a 5 sujeita ao máximo da espécie. O bioma selecionado não limita essa lista. A duração e a limpeza do evento não mudam.

O filtro vale também para chuvas menores e manuais. Neste mundo as montanhas e Mistlands já estão liberadas. Apenas Fish11 (Ashlands) e Fish10 (Deep North) são filtrados, respectivamente até defeated_queen e defeated_fader. A cada sorteio, as derrotas do mundo definem a lista de substituição entre Fish4_cave, Fish9, Fish12 e as espécies liberadas pelos dois chefes. A lista não depende do histórico individual. Eventos anteriores e inventários permanecem intactos.

Confirme "Limit=20; legendary only above 20; progression=queen,fader" no início e "ThorFish planned=" no próximo evento. Se a versão do agente mudar, confira se a lista lendária continua igual. Para testar o sorteio real localmente, compile tests/CheckDraw.cs com o mesmo csc do Build.ps1 e execute o binário passando os caminhos de ValheimUI.Agent.dll e build/server/FishTest.exe, nessa ordem. Use a cópia local do agente confiável do servidor e mantenha as DLLs fora do Git.
