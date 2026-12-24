# NINJAX 1.6.1

Inicializador alternativo do Roblox para Windows 10/11. Até a 1.2.0 ele se chamava Bloxstrash. É um derivado do [Bloxstrap / Corestrap](https://github.com/bloxstraplabs/bloxstrap) v2.12.0, de pizzaboxer e colaboradores, usado sob a licença MIT. Não tem ligação com o projeto original nem com a Roblox.

## Instalar

Abra o `NINJAX.exe` e siga o instalador. Não precisa instalar mais nada.

**Se você já tem o Bloxstrash:** não desinstale antes. Deixe ligada a opção "Trazer tudo do Bloxstrash" e o NINJAX leva as configurações, macros, mods, histórico e o Roblox já baixado, arruma os atalhos e remove o Bloxstrash.

**Se você já tem um NINJAX mais antigo:** só abra o novo e aceite a troca. Tudo que você configurou continua.

Se houver um Bloxstrap, Corestrap, Fishstrap, Froststrap ou Voidstrap, ele oferece trazer as coisas de lá.

O executável não tem assinatura digital, então o Windows pode mostrar o aviso do SmartScreen.

## Novo na 1.6.1

- Desempenho: avisa quando o gráfico está no máximo e alivia com um clique. É o que mais pesa com efeitos brilhantes e ao girar a câmera rápido.
- Desempenho: botão "Diagnóstico", que copia um resumo do PC e das opções para mandar a quem estiver ajudando. Não leva nome, conta nem link.
- Modo turbo: conserto. Com o gerenciador de FastFlags desligado, ou com um perfil de flags só para um jogo, a maior parte do turbo não chegava no Roblox.
- Modo turbo: as peças do mapa usam a versão com menos detalhe, para sobrar menos coisa para desenhar quando a câmera gira ou você se move rápido. Quem já está com o turbo ligado recebe sozinho.

## Novo na 1.6.0

- Apps: dá para escolher quando cada um abre: antes do Roblox, depois do Roblox, ao entrar no Roblox (quando a janela dele aparece) ou ao entrar em um jogo.
  - Os apps que você já tinha continuam abrindo depois do Roblox.
  - Cada app abre uma vez por abertura do Roblox. Trocar de servidor não abre de novo o que você fechou.
  - As duas últimas opções deixam o NINJAX aberto durante o jogo, mesmo com o modo turbo ligado.

## Novo na 1.5.9

- Se outro programa fechar e abrir o Roblox por conta própria, o NINJAX percebe e religa o teclado, a mira, o histórico e o resto. Ele fica de olho por 3 minutos depois que o jogo fecha.
- A atualização automática procura pelo número do repositório, e não mais pelo nome, que muda se a conta do GitHub mudar de nome.

## Novo na 1.5.8

- O aviso "O Roblox falhou ao iniciar" não aparece mais só porque o Roblox demorou para abrir. O NINJAX espera enquanto ele estiver aberto, e o teclado, a mira e os apps continuam funcionando.
- O limite de FPS volta a funcionar para quem teve o arquivo de configurações do Roblox estragado por outro programa.

## Novo na 1.5.7

- Rolar a página com a roda do mouse não troca mais a opção que você acabou de escolher em uma lista. Era assim que "Virar outra tecla" voltava para "Boost Tap" sem avisar.
- Teclado: "Virar outra tecla" já pede a tecla na hora, e avisa enquanto não tiver uma.
- Configurações: fechar sem salvar agora avisa sobre qualquer mudança, não só algumas.

## Novo na 1.5.6

- Configurações: botão "Salvar e abrir o Roblox". Se o Roblox já estiver aberto, ele pergunta antes de fechar e abrir de novo.

## Novo na 1.5.5

- Modo turbo: o NINJAX se fecha assim que o jogo abre, em vez de ficar usando memória. Por isso, com ele ligado não há histórico, status no Discord nem plano de alto desempenho.
  - Macros, mira, relógio, cores e outras opções que funcionam durante o jogo ainda deixam o NINJAX aberto.
- Modo turbo: usa o Direct3D 11 no lugar do Vulkan ou do OpenGL. Quem já tinha ligado o turbo recebe isso ao atualizar, e Desfazer continua voltando ao que era antes.
- Fora do turbo, o NINJAX devolve memória ao Windows depois que o jogo abre.

## Novo na 1.5.4

- Desempenho: modo turbo, para PC fraco. Um botão liga tudo que alivia, sobe um limite de FPS baixo para 120 e põe o gráfico no mínimo. Desfazer volta tudo como estava.
  - Só vale depois de salvar, fechar o Roblox por completo e abrir de novo pelo NINJAX.

## Novo na 1.5.3

- Não precisa mais instalar o .NET: ele já vem dentro do programa. Por isso o arquivo passou de 14 MB para uns 77 MB.

## Novo na 1.5.2

- O NINJAX se atualiza sozinho. Quando você abre o Roblox, ele procura uma versão nova no GitHub, instala e continua abrindo o jogo.
  - Se a internet ou o GitHub falhar, ou se o arquivo vier diferente do publicado, o jogo abre com a versão que você já tem.
  - Um link de servidor privado continua valendo depois da atualização.
  - Dá para desligar na página NINJAX, em Configurações.

## Novo na 1.5.1

- Mods: imagem da lua. Escolha um PNG ou JPG e veja antes como fica no céu. Apagar traz a original de volta.
  - O Roblox soma a lua ao céu, então preto e transparente somem e nada fica mais escuro que a noite. Imagem sem fundo transparente vira um quadrado aceso.
  - Só muda nos jogos que usam a lua do Roblox. O Blox Fruits, por exemplo, tem uma imagem dele para cada fase da lua, e essas continuam iguais.
- Foto de celular tirada em pé não fica mais deitada na imagem de fundo.

## Novo na 1.5.0

- Menu inicial novo, com três botões, a faixa do ninja no vento e um corte de espada quando o Roblox abre. As animações desligam em Aparência.
- Servidor privado: clique em "Iniciar em servidor privado" e cole o link, que o jogo já abre.
  - O servidor fica nos recentes, com a imagem do jogo e o nome que você quiser dar. Links abertos pelo navegador também entram na lista.
  - Voltar sozinho quando a conexão cai agora funciona em servidor privado, se você entrou por link.
  - A lista fica só no seu PC, em `PrivateServers.json`. Quem tiver esse arquivo consegue entrar nos servidores, então não mande para ninguém.
- Página Apps: programas, scripts e atalhos que abrem junto com o Roblox. O que já estiver aberto não abre de novo, e cada um pode fechar junto com o jogo.
- Teclado dividido em Teclas, Combos, Delays e Ajustes.
  - Combos: um aperto manda vários toques em ordem. O gatilho pode ser qualquer tecla ou os botões do meio e laterais do mouse. Roda uma vez, enquanto segura, ou liga e desliga.
  - Pacote do Blox Fruits: Anti Ken, C Long, FZ, FX, Spam de R, auto clique e Z X C F T E repetindo enquanto segura.
  - Delays: intervalo de cada tecla e combo a partir de 1 ms, com a medida do intervalo real.
  - Cada tecla pode ser desligada sem ser apagada.

Sobre as regras do Blox Fruits: a [página de ajuda da Gamer Robot](https://gamerrobot.com/pages/faq-merch-support) diz que exploit dá banimento e que auto clique não é punido no momento. Ela não fala de combo por macro, e outros jogadores podem denunciar no PvP.

## Novo na 1.4.0

As ideias vieram do Voidstrap e do Froststrap. O código é novo, nada foi copiado deles.

- Página Jogo: sensibilidade, Shift Lock, câmera, qualidade, tela cheia, volume, texto, transparência e estatísticas do próprio Roblox. Só o que você muda é aplicado.
  - Não deixar o Roblox em segundo plano, voltar sozinho ao servidor quando a conexão cai e título próprio na janela.
  - Escolher se o Roblox atualiza sempre, pergunta antes ou fica na versão que está.
- Página Tela: mira com prévia, relógio com tempo de jogo, saturação, contraste e temperatura, e resolução só enquanto joga.
- Desempenho: limite de processador, soltar memória com outra janela na frente e fechar o relatório de erros do Roblox.
- Histórico: atalho de cada jogo na área de trabalho, com o ícone dele, e um perfil de FastFlags por jogo.
- Aparência: cor própria e imagem de fundo.
- Mods: som de morte, imagem do Shift Lock e três ponteiros em forma de mira.
- Importar do Voidstrap, Froststrap e Fishstrap. Vem o que existe nos dois, e a instalação original não é alterada.
- Logo sem fundo.

Ficou de fora de propósito:

- Tudo que lê o cookie de login do Roblox, como trocar de conta e escolher a região do servidor. Quem tem esse cookie entra na sua conta sem senha.
- A troca de texturas do Voidstrap, que instala um certificado raiz no Windows e fica no meio da conexão.

## Novo na 1.3.0

- Nome, logo e ícones novos, com destaque vermelho.
- Mudança do Bloxstrash para o NINJAX sem começar do zero. O que você colocou por conta própria na pasta antiga fica lá.
- Os botões de apagar ficaram neutros, para não se confundirem com os principais.
- Desinstalar apaga o executável mesmo se a última mensagem ficar aberta, e remove também os atalhos criados pelo Windows na área de trabalho.

## Novo na 1.2.0

- Página Teclado, que só age com a janela do Roblox em foco:
  - Boost Tap: um aperto vira de 2 a 50 toques, com ou sem intervalo.
  - Repetir enquanto segura, travar a tecla e virar outra tecla.
  - Snap Tap em A/D e W/S.
  - Bloqueio da tecla Windows e do aviso das Teclas de Aderência.
  - Tecla para pausar tudo (F8) e área de teste na própria página.
- Desempenho: Modo de Jogo, gravação em segundo plano, aceleração do mouse, tela sempre ligada e prioridade menor para outros programas.

As teclas não são gravadas nem enviadas, e o jogo não é lido nem alterado. Alguns jogos proíbem macro e Snap Tap.

Se o Roblox estiver aberto como administrador e o NINJAX não, o Windows não deixa as funções de teclado agirem nele.

## Novo na 1.1.0

- Histórico: tempo jogado por jogo, com botão para entrar de novo. Fica só no PC e pode ser desligado.
- Prioridade do processo do Roblox.
- Plano de energia de alto desempenho só enquanto o Roblox está aberto. Se o PC desligar com o jogo aberto, o plano antigo volta na próxima vez que o NINJAX abrir.
- Cursor personalizado com qualquer PNG.
- ID próprio de aplicativo do Discord.

## O que mudou em relação ao Corestrap 2.12.0

**Novo**
- Downloads simultâneos (1 a 8), com porcentagem e velocidade na tela.
- Página Desempenho: limite de FPS, GPU de alto desempenho, otimizações de tela inteira e limpeza de registros.
- FastFlags: configurações prontas, perfis com nome, renderizador, nível de qualidade, céu cinza, grama e voxels.
- Editor de FastFlags sempre visível, mostrando o que o Roblox Player aceita ou ignora.
- Importação de configurações do Bloxstrap / Corestrap.
- Tema com destaque próprio, ou a cor do Windows.

**Corrigido**
- Editar uma FastFlag com o programa em outro idioma não salvava a mudança.
- Um pacote corrompido encerrava o programa na primeira falha. Agora tenta até 5 vezes.
- Uma resposta de erro do servidor era gravada como se fosse o pacote.
- Uma conexão travada podia ficar esperando para sempre.
- Configurações podiam ficar pela metade se o PC desligasse durante a gravação. Agora há cópia de segurança e restauração automática.
- O backup de FastFlags corrompidas ia parar dentro da pasta do Roblox.
- A preferência de GPU do Windows se perdia a cada atualização do Roblox.
- A instalação era abandonada no fim se o pacote do WebView2 não existisse.
- O tamanho do Studio não entrava no tamanho mostrado pelo Windows.
- Desinstalar escolhendo manter os dados podia apagar as configurações.

**Removido**
- Telemetria e envio de erros para os servidores do Corestrap, e o painel de notícias deles.
- Nome do PC e do usuário, que iam dentro do executável e do User-Agent.

## Limitações

- Toques muito rápidos podem ser juntados pelo jogo. Se um golpe do combo não sair, aumente o tempo dele em Delays.
- Um app aberto como administrador não fecha junto com o Roblox, porque o Windows não deixa.
- O link de servidor privado para de funcionar se o dono gerar outro.
- As cores da tela usam a lupa do Windows, então valem para todos os monitores. Com a lupa ou os filtros de cor do Windows ligados, um pode atrapalhar o outro.
- A mira e o relógio são uma janela por cima do jogo. Não aparecem se o Roblox estiver em tela cheia exclusiva.
- Uma versão antiga do Roblox para de entrar nos jogos depois de alguns dias. Aí é preciso atualizar.
- **FastFlags fora da lista oficial continuam sem efeito no Player.** Quem decide é o Roblox. A lista embutida é de 01/08/2026 (`Bloxstrap/Core/FlagAllowlist.cs`).
- O Discord Rich Presence usa o ID do projeto original se o campo de ID próprio, em Integrações, estiver vazio. Para distribuir, troque o padrão em `Integrations/DiscordRichPresence.cs`.
- Os textos novos existem em português e inglês. Nos outros idiomas aparecem em inglês.
- Os links de ajuda levam para a wiki do projeto original.
- O logo lembra a marca da Roblox. Para distribuir o programa, isso pode dar problema de direitos: troque `Bloxstrap/App.ico`, `Bloxstrap/Resources/IconBloxstrap.ico`, `NINJAX.png`, os dois `Wordmark` e a pasta `Menu`.

## Lançar uma versão

Aumente a versão nos dois lugares de `Bloxstrap/Bloxstrap.csproj`, escreva a parte "Novo na" neste arquivo com o mesmo número e envie para a `main`. O GitHub testa, compila e lança, e quem usa o NINJAX recebe na próxima vez que abrir o Roblox.

O repositório precisa ser público. O número dele fica em `ProjectRepositoryId`, em `Bloxstrap/App.xaml.cs`.

## Compilar

Com o SDK do .NET 8: `powershell -ExecutionPolicy Bypass -File build.ps1`

O namespace interno continua `Bloxstrap` para facilitar trazer correções do original.
