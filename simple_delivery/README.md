# [DXRP] Simple Delivery v1.1.2

## Idiomas

O HUD, o marcador e os editores no **R** têm traduções em inglês e português do Brasil e seguem o idioma carregado no cliente. As respostas administrativas e de entrega formatadas no servidor seguem o idioma do host. Os comandos e os nomes personalizados dos pontos permanecem como cadastrados.

Sem carga, o entregador vê o nome, a seta e a distância de cada depósito autorizado para seu emprego, do mais próximo ao mais distante. Com a **Backpack** equipada, mire no depósito e aperte **E** para ver o retrato do recebedor, o destino, a distância em linha reta, a recompensa e o perigo. Clique em **Ver carga** para conferir os itens, as quantidades e a ocupação projetada da bolsa. Na prévia, clique em **Coletar** para iniciar a entrega ou use **Voltar às rotas** para comparar outra opção. Repita a coleta enquanto houver espaço. Rotas já coletadas ficam acinzentadas, com o aviso **Em andamento**, e só voltam a aceitar coleta ao serem encerradas. A bússola indica todos os destinos ativos.

O resumo à direita aparece enquanto a Backpack está no inventário, inclusive quando outro equipamento está selecionado. Clique com o botão principal com a Backpack equipada para trocar o resumo pela visão detalhada, que agrupa a carga por rota. Mercadorias sem um ícone específico usam o ícone genérico de caixa. Segure a tecla de cursor do DXRP, **Alt** por padrão, para clicar nos botões da Backpack. Com Alt solto, clique novamente para fechar. Também é possível fechar com **Esc** ou trocando de equipamento. Entregue com **E** no NPC marcado para receber na carteira e liberar os espaços daquela carga.

A Backpack precisa estar equipada tanto na coleta quanto na entrega. O equipamento não pode ser largado nem cai na morte. Você pode guardá-la durante o trajeto. Cada unidade de mercadoria ocupa um espaço. O HUD mostra a ocupação total, como **3/5** para duas caixas e uma maleta na Backpack padrão. O seletor oferece novas cargas que cabem no espaço restante, e o servidor verifica novamente o espaço e a rota na confirmação.

Quando um depósito ou recebedor estiver pelo menos 2,5 m acima ou abaixo do jogador, a bússola mostra também a diferença de altura.

Ao mirar de perto em um depósito autorizado ou no recebedor da sua rota, aparece a dica de interação abaixo da mira. Se a bolsa estiver guardada, a dica pede para equipá-la. Ao mirar em um depósito restrito, a dica informa o emprego ou grupo necessário.

Use `/delivery status` ou `/delivery cargo` para listar as rotas e cargas ativas. Use `/delivery cancel <destino>` para cancelar a rota daquele destino. Com uma única rota ativa, basta `/delivery cancel`. Cancelar libera o espaço da rota escolhida. Desconexão, morte, troca de emprego ou troca de mapa encerram todas as rotas ativas e removem as cargas restantes sem pagamento. A coleta e a entrega também funcionam com `/delivery` diante do ponto. É possível transportar a carga num veículo e descer para entregar.

## Progressão do entregador

Cada jogador começa no nível 1. O seletor de rotas mostra o nível, o XP e as rotas bloqueadas. Também é possível consultar o progresso com `/delivery status`. A entrega concede XP somente quando o DXRP confirma o pagamento. O progresso é salvo por SteamID no servidor e vale em todos os mapas e empregos.

No depósito, mire e pressione **R**, abra **Rotas** e ajuste **Nível mínimo** e **XP da entrega**. Rotas existentes começam no nível 1 e concedem 10 XP. Defina a dificuldade com os campos já disponíveis de carga e perigo. O pagamento e o XP da rota são definidos na coleta.

O administrador pode editar `ProgressionLevels` na configuração de **Simple Delivery System** no DXRP. A primeira entrada é o nível 1 e deve começar em 0 XP. As demais devem ter valores de XP acumulado em ordem crescente. `RewardBonusPercent` é o bônus percentual da carteira para novas coletas no nível correspondente. A configuração padrão usa cinco níveis com 0, 100, 250, 500 e 900 XP e bônus de 0%, 5%, 10%, 15% e 20%.

## Grupo Courier no Market

Abra **Tab → Market** e procure o grupo **Courier** no catálogo. A Backpack padrão dos empregos sugeridos tem **5 espaços**. As ofertas pagas são **Backpack 1** por **$250** com **10 espaços**, **Backpack 2** por **$750** com **20 espaços** e **Backpack 3** por **$1.500** com **30 espaços**. A compra aplica o nível ao mesmo equipamento e preserva as cargas em andamento. Morrer, desconectar ou trocar de profissão devolve a Backpack ao nível padrão e libera a compra de upgrades novamente.

No portal do DXRP, aplique as três sugestões de **Content** e **Market** da revisão do addon. Em modos existentes, confira o preço da **Backpack 1** no Market, a configuração `BagCapacity` do sistema e o limite de um item por nível em **Content**. As sugestões de Market usam as tags `Delivery` e `DrugDelivery`.

## Descarte de carga e RP

Abra o HUD detalhado da Backpack e segure **Alt**. Use **Largar caixa** para cancelar uma rota escolhida ou **Largar todas as caixas** para cancelar todas. Confirme com a tecla pressionada. Depois de criar as caixas, o servidor libera os espaços da carga descartada.

Quem achar a caixa pode carregá-la com a **Hand** ou guardá-la no **Pocket** nativo do DXRP.

O entregador que largou a caixa pode recuperá-la enquanto ela estiver no mundo. Com a Backpack equipada, mire na caixa e pressione **E**. Se a rota continuar disponível e houver espaço, a caixa volta para a mochila e o destino reaparece na bússola. Os itens, as quantidades e a recompensa da coleta original são preservados. Morte, desconexão, troca de emprego ou uma nova coleta da mesma rota encerram a possibilidade de recuperar a caixa anterior.

## Mercado clandestino

Com a permissão `simple-delivery.manage`, mire no chão e execute `/deliverypoint buyer Mercado Clandestino`. Mire no comprador e pressione **R** para mudar nome, ativação, aparência e preços. Use, por exemplo, `Suprimentos: 40; Maleta: 120; @box: 20`. Os valores são por unidade, de $1 a $100.000, para até 24 tipos por comprador. `@box` representa a caixa padrão das rotas. O comprador precisa de um preço para cada item da caixa.

Para vender, guarde no Pocket uma caixa que outro entregador descartou e tire-a do Pocket perto do comprador. Mire no NPC, pressione **E** para receber a cotação no chat e pressione **E** novamente em até oito segundos para confirmar. O pagamento soma quantidade × preço de cada item da caixa e consome a caixa após a confirmação do DXRP. O comprador só negocia caixas físicas geradas pelo Simple Delivery. Os compradores e seus preços ficam salvos por mapa.

## Instalação no DXRP

1. Abra `simple_delivery.sbproj` no editor do s&box e confira a importação do manifesto `Assets/addons/simple_delivery/simple_delivery.dxaddon`. Publique com DXRP (`dxura.rp`) como jogo principal. Se já publicou o Simple Delivery, atualize o mesmo item do Workshop.
2. Adicione o addon ao seu modo no portal do DXRP e habilite **Simple Delivery System** e **Backpack** em **Content**. As sugestões de emprego já incluem a bolsa. Para um emprego existente, adicione **Backpack** ao equipamento do cargo no slot **Utility**.
3. Atribua ao cargo administrativo a permissão **Configurar pontos de entrega**. O identificador esperado é `simple-delivery.manage`. Confira o identificador exibido pelo portal para o addon publicado.
4. Adicione o Workshop ID do addon à configuração do servidor dedicado e recarregue o modo. Cadastre o depósito e os destinos em cada mapa que usar.

O ícone da Backpack é carregado pelo script do addon e aplicado ao seletor de equipamento do DXRP no cliente. A imagem fonte está em `Assets/resources/ui/equipment/simple_delivery_backpack.png`. Em **Files**, o Workshop Publisher lista o script que contém a imagem.

Se o comando informar que o sistema está indisponível, confira se **Simple Delivery System** está ativo em **Content** no modo em execução. No log do host, procure `Addon systems: attached 'SimpleDeliverySystem'` para confirmar que o DXRP criou o sistema.

O nome exibido da sugestão **Entregador de Drogas** vem da chave `simple.delivery.job.drug-courier.name` em `Assets/localization/simple_delivery.lang`. Edite o valor no idioma desejado para renomear o emprego na interface. O depósito configurado para um emprego usa o ID do cargo no DXRP, então o vínculo é preservado ao renomear o mesmo cargo.

## Pontos no mapa

Com a permissão de configurar pontos, mire de perto no recebedor ou no depósito e aperte **R**. No recebedor, use **Detalhes** para editar o nome e alternar entre Ativo e Inativo. Na aba **Aparência**, alterne entre as roupas Casual, Esportivo e Urbano e as expressões Neutro, Sorriso e Sério. Arraste o modelo na prévia 3D ou use as setas para girá-lo. **Salvar ponto** aplica as alterações ao NPC. O recebedor inativo continua no mapa para que possa ser reativado e deixa de aparecer no seletor.

No painel do depósito, use **Detalhes** para editar o nome, **Acesso** para escolher o emprego ou grupo e **Rotas** para configurar a rota selecionada. Mudar de aba mantém as alterações em edição. Em **Rotas**, os campos mostram a recompensa e a carga efetivas, inclusive os padrões. Clique em **Perigo** para alternar entre **Baixo**, **Médio** e **Alto**. **Salvar alterações** aplica as edições. Rotas antigas exibem perigo baixo. Limpar o campo de recompensa restaura o padrão do sistema.

Depósitos novos começam sem rotas. No painel **R** do depósito, use as setas para escolher um destino sem vínculo e clique em **Vincular**, depois em **Salvar alterações**. Para retirar uma rota, escolha o destino vinculado e clique em **Desvincular**. Para transferir uma rota entre depósitos pelo painel, desvincule primeiro no depósito de origem.

Em **Quem pode fazer entregas**, selecione um **Emprego** ou um **Grupo de empregos** do modo DXRP. As opções são exclusivas. A regra vale para a coleta e a entrega das rotas daquele depósito. Se ambos os campos estiverem em **Nenhum**, o depósito fica indisponível até que você escolha quem pode acessá-lo. Configure também os depósitos antigos que usavam **Regra padrão**. Inclua a Backpack no slot Utility de cada emprego autorizado.

Para configurar a carga da rota selecionada, digite, por exemplo, `Suprimentos: 2; Maleta: 1` e clique em **Salvar alterações**. A lista aceita até oito tipos de item, com 1 a 99 unidades de cada. Deixar o campo vazio restaura uma caixa de entrega, também usada em destinos de versões anteriores. Alterações se aplicam às novas coletas.

Olhe para o chão plano onde quer colocar o ponto e use um dos comandos abaixo.

| Comando | Efeito |
| --- | --- |
| `/deliverypoint depot Central` | Cria o depósito Central. Repita com o mesmo nome para movê-lo. |
| `/deliverypoint destination-at Central \| Hospital` | Cria ou move o recebedor Hospital e o vincula ao depósito Central. |
| `/deliverypoint link Central \| Hospital` | Vincula um recebedor existente ao depósito Central sem mover o NPC. |
| `/deliverypoint destination Hospital` | Cria um recebedor sem vínculo, disponível para seleção no painel do depósito. Ao mover um recebedor existente, preserva o vínculo atual. |
| `/deliverypoint reward 250 Estação Central` | Define $250 para novas entregas na Estação Central. |
| `/deliverypoint reward default Estação Central` | Volta a usar o valor padrão do sistema para esse destino. |
| `/deliverypoint list` | Exibe o status do depósito e a primeira página de destinos com recompensa e disponibilidade. |
| `/deliverypoint list 2` | Exibe a segunda página, quando houver mais de oito destinos. |
| `/deliverypoint buyer Mercado Clandestino` | Cria ou move o comprador clandestino com esse nome. |
| `/deliverypoint remove-buyer Mercado Clandestino` | Remove o comprador clandestino. |
| `/deliverypoint remove Hospital` | Remove o destino Hospital. |
| `/deliverypoint remove-depot Central` | Remove o depósito Central depois que seus destinos forem removidos ou vinculados a outro depósito. |

Os depósitos, destinos e vínculos ficam gravados nos arquivos `simple_delivery_*_0.json` e `simple_delivery_*_1.json` em `FileSystem.Data` do servidor. A cada edição, o addon grava no arquivo alternado e conserva a versão anterior para recuperação. Ao abrir um mapa com pontos da versão anterior, os destinos são vinculados ao depósito que já existia, preservando posição, recompensa e carga. Se o mapa já estava sem depósito, use `vincular` após cadastrar um. Cada destino precisa respeitar `MinimumRouteDistance` em relação ao depósito ao qual pertence.

Destinos cadastrados em versões anteriores herdam o valor padrão. Mover um destino preserva a recompensa configurada. Alterar a recompensa afeta as próximas coletas. Cada caixa em trânsito mantém o valor anunciado ao ser retirada.

A listagem distingue recompensas padrão e personalizadas. Um destino fica indisponível se o NPC ou o depósito estiver indisponível, se faltar um depósito ou se o destino estiver abaixo da distância mínima. Ao criar ou mover um ponto, a confirmação exibe o nome, as coordenadas e, para destinos, a recompensa. Criações, mudanças de posição, remoções e alterações de recompensa salvas ficam no log do servidor sob `[Simple Delivery]`, com o mapa, o SteamID de quem fez a edição e os valores anteriores e novos quando aplicável.

## Configuração do sistema

| Opção | Padrão | Efeito |
| --- | --- | --- |
| `MinimumRouteDistance` | `256` | Distância em unidades do mapa entre depósito e destino. O padrão equivale a cerca de 6,5 m. |
| `BagCapacity` | `5` | Capacidade da Backpack padrão. Cada unidade ocupa um espaço. |
| `Bag1Capacity`, `Bag2Capacity`, `Bag3Capacity` | `10`, `20`, `30` | Capacidade dos três upgrades. A capacidade máxima é 792. |

Defina a recompensa de cada rota no painel **R** do depósito, de $1 a $100.000. Rotas sem um valor próprio usam $150.

## Teste em servidor

Com rotas ativas, compre a **Backpack 1** no grupo **Courier**. Confirme o preço, o aumento de 5 para 10 espaços e a carga preservada. Teste separadamente morte, reconexão e troca de emprego. Nos três casos, confira a volta a 5 espaços e a possibilidade de recomprar. Reabra o seletor quando a bolsa estiver cheia e confira se a rota ativa ainda aparece acinzentada. Confira o retrato de um recebedor que teve a roupa ou o rosto alterado.

Colete duas rotas com cargas diferentes. Troque de equipamento e confira o resumo à direita. Equipe a Backpack e clique para abrir o HUD detalhado. Com **Alt**, descarte uma rota e confirme que a outra continua no HUD e na bússola. Descarte o restante e teste pegar a caixa com a **Hand** e com o **Pocket**. Configure os preços no comprador pelo **R** e venda uma caixa com outro jogador. Confira a cotação, a remoção da caixa e um único crédito. Teste uma caixa própria, um item nativo e uma caixa com um item sem preço.

Abra o seletor com dois destinos de perigos e valores diferentes. Escolha cada um e confira o destino no guia e o pagamento na carteira. Deixe o seletor aberto enquanto outro administrador altera uma rota e confirme que a coleta pede para abrir o seletor novamente. Com outro emprego, mire no depósito e confira se a dica mostra o cargo ou grupo exigido.

Confira na prévia uma rota com vários itens e uma que usa a caixa padrão. Volte à lista e compare outro destino antes de coletar. Após confirmar, confira se os slots e as quantidades da bolsa correspondem à prévia. No painel do depósito, altere nome, acesso e recompensa alternando entre as abas, salve uma vez e reabra para verificar os três campos.

Teste com dois jogadores e dois destinos. Antes da coleta, confira se o guia indica o depósito. Quando os jogadores tiverem destinos diferentes, confira se cada um vê o marcador acima do próprio NPC. Ao concluir ou cancelar, confira se o marcador some e o guia volta ao depósito. Confirme que um jogador de outro emprego não consegue coletar, que visitar o destino errado mantém a caixa e que pressionar **E** repetidamente no destino certo credita a carteira uma só vez. Teste também mover e remover o depósito, reiniciar o mapa, morrer, trocar de emprego e desconectar durante uma rota.

Configure recompensas diferentes em dois destinos. Confira o valor no chat ao coletar e altere a recompensa enquanto um entregador ainda estiver com uma caixa. Ele deve receber o valor da coleta. A próxima caixa destinada ao mesmo NPC deve usar o valor novo. Após reiniciar o servidor, confira se os valores configurados ainda estão ativos.

Em um cliente conectado ao dedicado, abra os dois painéis com **R** e confira a disponibilidade para cargos com e sem permissão. Renomeie um recebedor durante uma entrega, confirme que o guia acompanha o novo nome e depois desative o recebedor e confira se ele sai das rotas. Reative o NPC, altere roupa e expressão e verifique a aparência com dois clientes. No depósito, confirme a alteração do nome e da recompensa de uma rota após reiniciar.

Use `/deliverypoint list` com um destino que usa o padrão e outro com recompensa personalizada. Em um mapa de teste, remova o depósito e confira o motivo exibido para os destinos. Refaça o cadastro e confira no log do servidor o registro da remoção e da criação.
