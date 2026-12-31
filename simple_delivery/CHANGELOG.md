# Simple Delivery

Melhorias futuras em discussão estão no [TODO](TODO.md).

## v0.2.4 · Validada no servidor

- Coleta de caixas no depósito, entrega a NPCs e pagamento na carteira.
- Depósito e destinos persistentes por mapa.
- Guia de rota no topo da tela com destino, direção e distância. O estilo viaja no próprio script publicado no Workshop.
- Fluxo de entrega validado no servidor com dois entregadores.

## v0.3.0 · Navegação

- Marcador acima do NPC da rota atual, visível ao entregador responsável.
- Direção e distância do depósito no HUD quando o entregador está sem caixa.
- Retorno da indicação do depósito ao concluir ou cancelar a entrega.

**Aceite.** Dois entregadores com destinos diferentes veem seus próprios marcadores. Ao concluir ou cancelar, a indicação anterior desaparece.

## v0.4.0 · Pagamento por destino

- Recompensa configurável por destino com `/entregaponto recompensa <valor|padrao> <nome>`.
- Valor padrão do sistema para destinos sem recompensa própria, inclusive os já cadastrados.
- Valor anunciado na coleta e mantido até a conclusão da rota, mesmo se um administrador editar a recompensa.

**Aceite.** Duas entregas para destinos com recompensas diferentes creditam os valores corretos. Um destino antigo continua pagando o valor padrão. Cada entrega gera um único crédito, mesmo com interações repetidas.

## v0.5.0 · Administração dos pontos

- Listagem paginada com recompensa padrão ou personalizada e motivo de indisponibilidade de cada destino.
- Nome, coordenadas e recompensa na confirmação de cadastro ou mudança de destino.
- Log de criações, mudanças de posição, remoções e alterações de recompensa com mapa, SteamID e dados anteriores e novos.

**Aceite.** Um administrador consegue identificar um destino fora das regras de distância, corrigir a configuração e confirmar que ela reaparece após reiniciar o servidor.

## v0.6.0 · Editores no mundo

- Painel no **R** para editar nome, roupa, expressão facial e disponibilidade do recebedor.
- Painel no **R** para renomear o depósito e consultar e editar as recompensas das rotas.
- Edições validadas no servidor com a permissão de configuração dos pontos e registradas no log.

## v0.6.1 · Inglês e português do Brasil

- Catálogo de traduções para o HUD, os editores, a ajuda dos comandos e as mensagens do servidor.
- Descrições bilíngues no manifesto para o portal do DXRP.

## v0.7.0 · Prévia de aparência

- Abas Detalhes e Aparência no editor do recebedor.
- Prévia 3D local, com rotação por arraste ou pelas setas, e atualização de roupa e expressão.
- Aparência aplicada ao NPC do servidor ao salvar o ponto.

## v0.8.0 · Inventário de carga

- Bolsa visível na mão enquanto o jogador leva uma carga, com inventário de entrega acessível por `/entrega carga`.
- Itens e quantidades configuráveis por destino no editor do depósito.
- Limpeza da carga de sessão ao entregar, cancelar ou desconectar.

## v0.8.1 · Encerramento do mapa

- A limpeza de pontos, rotas, carga e HUD aceita estado parcialmente inicializado durante o encerramento ou a recarga da cena.

## v0.8.2 · Bolsa de Entregas equipável

- Equipamento do slot Utility com clique principal para alternar o HUD compacto de itens e quantidades.
- Prévia da carga somente para leitura, sem modelo 3D equipado e sem a bolsa visual que seguia o entregador.

## v0.8.3 · Salvamento de carga e recompensa

- Campos preenchidos com a carga e a recompensa efetivas, inclusive os padrões.
- O botão Salvar alterações grava a configuração da rota selecionada junto ao nome do depósito.
- O painel aguarda a confirmação do estado salvo pelo servidor.

## v0.9.0 · Acesso por depósito

- Seleção de emprego ou grupo no painel do depósito, com validação de acesso à coleta e à entrega no servidor.
- Depósitos existentes usam a regra padrão até receberem uma configuração própria.

## v0.9.1 · Capacidade da Bolsa de Entregas

- Bolsa equipada obrigatória para coletar e entregar.
- Capacidade padrão configurável, com filtro de rotas na coleta e indicador de ocupação no HUD.

## v0.10.0 · Múltiplos depósitos

- Vários depósitos por mapa, cada um com suas rotas e sua regra de acesso.
- HUD com seta e distância para todos os depósitos autorizados quando o entregador está sem carga.
- Migração dos destinos existentes para o depósito salvo nas versões anteriores.

## v0.10.1 · Seleção de rotas no depósito

- Depósitos novos começam sem rotas e destinos cadastrados sem depósito ficam disponíveis para vincular no painel do R.
- O painel permite vincular e desvincular a rota selecionada. Vínculos já salvos são preservados.

## v0.10.2 · Configuração pelo depósito

- Acesso definido pelo emprego ou grupo selecionado no painel do depósito. Selecione o acesso nos depósitos que usavam a regra padrão.
- Recompensa configurada por rota no painel. Rotas sem valor próprio usam $150. O portal mantém a distância mínima e a capacidade da bolsa.

## v0.10.3 · Comandos em inglês

- Use `/delivery` nas entregas e `/deliverypoint` para administrar depósitos e destinos. A ajuda mostra os subcomandos em inglês nos dois idiomas.

## v0.11.0 · Escolha de rota no depósito

- A dica de depósitos restritos identifica o emprego ou grupo necessário.
- O painel administrativo permite definir perigo baixo, médio ou alto para cada rota.
- A coleta abre um seletor com destino, distância, recompensa e perigo. O servidor valida novamente a rota escolhida antes de liberar a carga.

## v0.11.1 · Prévia da carga e abas do depósito

- Prévia dos itens e quantidades antes da confirmação da coleta.
- Slots com ícones e quantidades na prévia e no HUD da bolsa.
- Abas Detalhes, Acesso e Rotas no painel do depósito, com os campos preservados ao trocar de aba.

## v0.12.0 · Rotas simultâneas

- A capacidade restante da bolsa controla quantas rotas cabem. A bússola exibe todos os destinos ativos e agrupa entregas para o mesmo NPC em um contador.
- A bolsa agrupa as cargas por rota. Entrega, pagamento e cancelamento são independentes por rota.

## v0.13.0 · Mochilas e roubo de carga

- Market no depósito com três níveis de mochila e capacidades e preços configuráveis. O nível comprado substitui o anterior e preserva a carga ativa.
- O Ladrão pode roubar uma carga por vez de um entregador imobilizado e consultar os itens roubados. A rota afetada é cancelada e as demais continuam ativas.

## v0.13.1 · Market dos Entregadores no Tab

- A compra de mochilas fica na aba da profissão do menu Tab. O painel do depósito continua dedicado à seleção das rotas.

## v0.13.2 · Backpack no Market do DXRP

- Opção Backpack dentro da aba Market. O catálogo nativo do DXRP continua acessível na mesma aba.
- Nome Backpack nos dois idiomas e ícone branco preenchido no seletor de equipamentos.

## v0.13.3 · Correção do Market no Breen

- Corrigido o registro da aba Market. O addon prepara a aba antes de substituir o registro nativo e recarrega o menu ao carregar o script ou atualizar o modo.

## v0.14.0 · Grupo Courier no Market

- Backpack 1, 2 e 3 no grupo Courier do catálogo nativo, com preços e restrições de emprego definidos no Market do portal.
- Compras nativas aplicam o nível ao equipamento e preservam as rotas ativas. Níveis comprados nas versões anteriores mantêm sua capacidade.

## v0.15.0 · Retratos de rota e descarte de carga

- O seletor mostra o retrato do recebedor e marca cada rota ativa como Em andamento. O servidor bloqueia uma nova coleta da mesma rota.
- Backpack padrão com 5 espaços e Backpack 1 por $250 com 10 espaços.
- Descarte voluntário pelo HUD da Backpack. Cada rota gera uma caixa recolhível no Pocket do DXRP.

## v0.15.1 · Controles da Backpack e upgrades por vida

- A Backpack usa a tecla de cursor do DXRP, Alt por padrão. O HUD fecha com Esc ou pelo próprio clique após soltar a tecla.
- Upgrades são temporários. Morte, desconexão ou troca de profissão restauram a Backpack padrão e liberam novas compras.
- Caixas largadas podem ser agarradas com a Hand ou recolhidas pelo Pocket.

## v0.15.2 · Correção do clique com Alt

- O HUD da Backpack tem sua própria camada. Enquanto Alt estiver pressionado, ela recebe cliques acima dos controles do DXRP, sem fechar a bolsa ao usar o botão de descarte.

## v0.16.0 · Backpack e mercado clandestino

- O resumo da Backpack fica visível à direita enquanto ela estiver no inventário e sai de cena ao abrir o HUD detalhado.
- O HUD detalhado permite descartar a caixa de uma rota ou todas as caixas de uma vez. O descarte libera espaço e cancela as rotas correspondentes.
- O comprador clandestino usa o painel **R** para editar nome, aparência, ativação e preço por unidade. A revenda aceita caixas do addon descartadas por outro entregador e retiradas do Pocket ao lado do comprador.

## v0.16.1 · Recuperação de carga

- O entregador pode recuperar sua caixa com **E** enquanto ela estiver no mundo e a Backpack equipada tiver espaço. O destino volta à bússola com a carga e a recompensa originais.
- Uma nova coleta da mesma rota encerra a recuperação da caixa anterior. A revenda continua disponível para caixas elegíveis de outros entregadores.

## v1.0.0 · Versão estável

- A Backpack não pode ser largada como equipamento e não cai na morte. As ações de descarte da carga continuam no HUD detalhado.
- O pacote do Workshop inclui o ícone da Backpack usado pelo HUD nativo.

### Validação da publicação

- Validar a atualização do Workshop com pontos cadastrados na v0.2.4 e com recompensas configuradas nas versões seguintes.
- Conferir a publicação do script, do manifesto e do guia no cliente conectado ao servidor dedicado.
- Validar coleta, rota, entrega, cancelamento e troca de emprego com dois jogadores, incluindo reinício e troca de mapa.

**Aceite.** Os pontos existentes carregam após a atualização, o guia acompanha cada jogador e cada entrega concluída gera um único pagamento.

## v1.1.0 · Níveis e progressão

- O painel **R** do depósito configura o nível mínimo e o XP de cada rota.
- O seletor mostra nível, XP, recompensa e rotas bloqueadas. O host valida o nível ao coletar.
- Cada entrega paga concede XP uma vez. O progresso fica salvo por jogador e as faixas de XP e bônus por nível podem ser configuradas no DXRP.

## v1.1.1 · Ícone da Backpack no servidor

- O script aplica a textura da Backpack diretamente ao slot no seletor de equipamento nativo do DXRP. O PNG fica no script publicado pelo Workshop.

## v1.1.2 · Correção do seletor de rotas

- O seletor recria os botões ao abrir no depósito, evitando callbacks antigos após recarregar o script. A confirmação consome a seleção após a validação da rota.
- O HUD carrega o ícone da Backpack diretamente do script. Falhas na aplicação da imagem não interrompem o seletor de rotas.

Os patches de cada série, como a v0.3.1, ficam reservados a correções encontradas nos testes ou no servidor.
