# TODO do Simple Delivery

Os números indicam a ordem sugerida de implementação. A complexidade estima o trabalho de implementação e os testes no DXRP.

- **Baixa** · Alteração localizada que reaproveita dados e interface existentes.
- **Média** · Nova interface, configuração ou asset que precisa ser integrado e testado no jogo.
- **Alta** · Mudança no estado da entrega, na persistência ou no pagamento, com validação no servidor.
- **Muito alta** · Mudança no modelo da rota com impacto na administração, no inventário e na migração dos dados.

## Acesso aos depósitos

- [x] **01 · Baixa** · Ao mirar em um depósito sem acesso, mostrar uma dica com o emprego ou grupo exigido. Exemplo para o emprego Entregador: **Vire Entregador para obter a carga**.

## Escolha de rota no depósito

- [x] **02 · Média** · Permitir configurar o nível de perigo por rota no painel administrativo do depósito. Níveis: baixo, médio e alto.
- [x] **03 · Alta** · Abrir um HUD no depósito para o entregador escolher entre as rotas disponíveis. Exibir destino, distância estimada em linha reta, recompensa e nível de perigo de cada rota. Ao confirmar a escolha, validar no servidor se a rota ainda está disponível e se a carga cabe na bolsa.
- [x] **04 · Média** · Mostrar nesse HUD os itens e as quantidades da rota selecionada antes de confirmar a coleta.

## Carga no inventário e itens por destino

- [x] **05 · Média** · Exibir a carga no HUD da bolsa em slots de inventário, com ícone e quantidade por mercadoria. Usar um ícone genérico quando o item não tiver ícone próprio.
- [x] **Média** · No painel do depósito, permitir que a administração configure os itens e as quantidades exigidos para cada destino.
- [x] **Alta** · Colocar a mercadoria no inventário de sessão na coleta, vinculada à rota.
- [x] **Alta** · Consumir no servidor a carga vinculada à rota quando ela for entregue ao destinatário correto, antes do pagamento.
- [x] **Média** · Ao cancelar a rota ou desconectar, remover do inventário a carga restante vinculada à rota. A rota cancelada ou interrompida termina sem pagamento.
- [x] **Baixa** · Aplicar a mesma limpeza ao morrer ou sair do emprego, mantendo o encerramento de rota já existente.

**Exemplo.** O Hospital pede 2 caixas de suprimentos e 1 maleta. Os três volumes pertencem à mesma parada do Hospital.

## Painel administrativo e níveis de entrega

- [x] **06 · Média** · Organizar o painel **R** do depósito em abas, reaproveitando o padrão de **Detalhes** e **Aparência** do recebedor. Abas: **Detalhes**, **Acesso** e **Rotas**. Preservar os campos em edição ao trocar de aba.
- [x] **07 · Alta** · Permitir ao admin definir o nível exigido por rota no painel do depósito. Exibir o requisito no seletor de rotas e validar o nível do entregador no servidor antes de liberar a carga. Definir um nível inicial compatível com as rotas existentes.

## Prazo e recompensa por tempo

- [ ] **08 · Alta** · Permitir definir um limite de tempo por rota no painel do depósito. Iniciar a contagem na coleta, mostrar o tempo restante no HUD e encerrar a entrega sem pagamento, removendo a carga restante, se o prazo expirar.
- [ ] **09 · Alta** · Variar a recompensa conforme o tempo de conclusão. Definir a recompensa-base e o bônus por rapidez por rota. Calcular o bônus no servidor ao concluir a rota usando a mesma contagem iniciada na coleta.

## Modelo da Backpack

- [ ] **10 · Média** · Criar um modelo 3D exibido quando a bolsa estiver equipada. Sugestões de modelo incluem bolsa de lona transversal, mochila de entregador ou bolsa térmica retangular. A bolsa de lona é uma opção que combina com entregas comuns e clandestinas.

## Progressão do entregador

- [x] **15 · Muito alta** · Dar progresso persistente ao entregador quando concluir uma rota. Permitir ao admin configurar os níveis, o progresso concedido por rota, os requisitos para subir de nível e como recompensa e dificuldade aumentam. Liberar rotas conforme o nível e mostrar o progresso do jogador. Contabilizar apenas uma conclusão por rota.

O requisito de nível e a progressão entram juntos na v1.1.0.

## Upgrades da bolsa e rotas simultâneas

- [x] **17 · Muito alta** · Permitir aceitar rotas diferentes enquanto houver espaço na bolsa. Exibir todos os destinos ativos na bússola e agrupar a carga por rota no HUD. Mostrar o retrato do recebedor no seletor e marcar a rota em andamento sem permitir nova coleta até encerrá-la.
- [x] **16 · Alta** · Vender **Backpack 1**, **Backpack 2** e **Backpack 3** no grupo **Courier** do Market nativo. A compra substitui o nível no mesmo slot e preserva as cargas das rotas ativas. Configurar preços no Market e capacidades no sistema de entregas.

**Exemplo.** O entregador coleta 4 unidades para o Hospital e 6 para o Mercado em uma bolsa de 10. Pode entregar em qualquer ordem e aceitar outra rota assim que liberar espaço suficiente.

## Roubo de carga e mercado clandestino

- [x] **18 · Descarte · Alta** · Permitir ao entregador largar a carga pelo HUD da Backpack. Criar uma caixa por rota e cancelar as rotas após a criação de todas as caixas. Permitir recolher as caixas pelo Pocket nativo do DXRP.
- [x] **18 · Revenda · Muito alta** · Criar o NPC do mercado clandestino com configuração pelo **R** e preço por item. O jogador retira do Pocket uma caixa descartada por outro entregador e confirma a revenda perto do NPC. Cada caixa vendida é consumida após o pagamento.

## HUD permanente e visão detalhada da Backpack

- [x] **19 · Alta** · Mostrar o resumo atual à direita sempre que a Backpack estiver equipada no inventário. O resumo exibe a carga e a capacidade, sem botão **×** nem ações de descarte. Ao clicar com a Backpack selecionada, abrir um HUD maior com os itens agrupados por entrega, um botão para dropar cada entrega separadamente e **Dropar tudo**. Validar no servidor as rotas selecionadas e só cancelar as entregas cujas caixas forem criadas.
