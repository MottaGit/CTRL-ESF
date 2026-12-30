# CLAUDE.md — design e interação do frontend

Regras de interface do Ctrl ESF, tiradas das convenções que Jira, Trello, Linear, Asana e Notion têm em comum. Valem
para toda tela nova e para toda tela que for mexida. Arquitetura, tokens e comandos estão no [CLAUDE.md da raiz](../CLAUDE.md);
este arquivo diz **como a tela deve ser**.

## Como ler

- Cada regra tem um código (ex.: `Q3`) para ser citada em revisão: "o cartão viola Q3".
- Depois do travessão vem de onde a regra saiu:
  - **ADS:** o Atlassian Design System, o padrão visual publicado do Jira e do Trello. Conta como "Jira e Trello".
  - **Jira, Trello, Linear, Asana, Notion:** o comportamento documentado do produto.
  - **casa:** decisão do Ctrl ESF, onde os cinco não dizem nada ou onde o projeto diverge de propósito. O motivo vem junto.
- Quando 3 ou mais dos cinco fazem igual, a regra é convenção de mercado: não a quebre sem motivo escrito no código.
- Valor em px que não está num token vira token ou classe em `styles/`; nunca número solto no componente.

## 1. Estrutura da página

- **P1** O app tem três faixas fixas: menu lateral à esquerda, barra fina no topo (busca, agenda, avisos, conta) e o conteúdo. —
  Jira, Linear, Notion, Asana
- **P2** O cabeçalho da página segue esta ordem: trilha (opcional), título `h1`, ações à direita na mesma linha do título,
  abas logo abaixo e a barra de ferramentas embaixo das abas. Só um cabeçalho por página, nunca dentro de janela. — ADS (Jira/Trello)
- **P3** Subtítulo do cabeçalho só quando traz um dado (contagem, período, programa). Instrução de uso não vai no
  cabeçalho: vai para a Ajuda. — Linear (menos texto em cabeçalhos e painéis)
- **P4** A barra de ferramentas é uma linha só: busca e filtros à esquerda; troca de visão e opções de exibição à direita. —
  Linear, Notion, Trello, Jira
- **P5** Largura máxima do conteúdo: listas e painéis até `--content-max`; texto corrido até 864 px; formulário de
  página até `.measure` (620 px); o quadro kanban ocupa a largura toda. — ADS (largo 1296 px, estreito 864 px, quadro
  fluido, campos de até 500 px)
- **P6** Seções de uma mesma coisa (Andamento, Tarefas, Equipe…) são abas horizontais embaixo do cabeçalho, nunca itens
  do menu lateral. — Jira, Trello, Asana, Linear
- **P7** Item aberto (tarefa, registro, voluntário) abre sem perder a lista de onde veio e tem endereço próprio
  (`?tarefa=id`): o link copiado abre o mesmo item. — Linear, Notion, Asana (painel ou peek); Jira (link do item)
- **P8** Dentro do item aberto há duas áreas: conteúdo à esquerda (título, descrição, checklist, anexos, comentários) e
  propriedades à direita (status, responsável, prazo, onde fica), numa coluna de 280 a 320 px. Na largura de celular,
  as propriedades sobem e o conteúdo vem embaixo. — Jira (campos de descrição × campos de contexto); ADS (painel ≥ 320 px)
- **P9** Status e a ação principal do item ("Concluir") ficam no topo do item aberto e não somem ao rolar. — Asana
  ("Mark complete" no topo); Jira (reclamação geral quando o status saiu do lugar)

## 2. Navegação

- **N1** Ordem do menu lateral: primeiro o que é da pessoa (Início), depois as áreas compartilhadas (Projetos, Tarefas,
  Voluntários, Relatórios), por último a administração (Configurações, Nacional). — Jira, Linear, Notion, Asana, Trello
  - Cada item tem ícone e nome, com 12 px de margem até a borda do menu e mais 12 px dentro do item; o projeto leva o
    ícone e a cor do programa. Só palavras, encostadas na borda, ficou vazio demais (testado e recusado). Depois das
    seções vêm os projetos da pessoa; Configurações fica no pé. — casa; Linear, Notion (itens da pessoa no menu)
- **N2** Item ativo do menu tem fundo próprio **e** um segundo sinal (traço ou peso da letra); nunca só a cor. Um item
  marcado por vez: no projeto que está no menu, a marca é dele, não de "Projetos". A cor de seleção não é a de link
  nem a de foco. — ADS
- **N3** Busca e "criar tarefa" ficam a um clique de qualquer tela, cada um com atalho de teclado (`/` busca, `C` cria). —
  Jira, Trello, Linear, Notion, Asana
- **N4** Trilha (programa › projeto) mostra hierarquia, não histórico: a página atual vem por último e sem link; no
  celular, só o nível de cima. — ADS; casa (NN/g)
- **N5** Configurações usam um menu lateral próprio em grupos (Você / Núcleo / Integrações), uma página por assunto;
  quem não tem permissão não vê o item (não aparece desabilitado). — Linear, Notion
- **N6** No celular, o menu vira barra inferior com no máximo 5 destinos, cada um com ícone **e** texto. — Linear, Notion
  (barra inferior); casa (NN/g: até 5 itens)

## 3. Hierarquia e letra

Só os tokens `--fs-*` do `base.css`. Na tela do app, use estes papéis:

| Papel | Token | Peso | Fonte |
| --- | --- | --- | --- |
| Título da página (`h1`) | `--fs-2xl` (24) | 600 | ADS heading.large |
| Título de janela e de item aberto | `--fs-xl` (20) | 600 | ADS heading.medium |
| Título de seção | `--fs-lg` (16) | 600 | ADS heading.small |
| Título de painel, nome em lista | `--fs-md` (14) | 600 | ADS heading.xsmall |
| Texto, botões, campos, células | `--fs-md` (14) | 400 / 500 | ADS body |
| Linha secundária, rótulo de campo | `--fs-sm` (13) | 400 / 500 | casa |
| Metadado, cabeçalho de tabela, dica | `--fs-xs` (12) | 400 / 600 | ADS body.small |

- **H1** Só os tamanhos da tabela acima. `--fs-2xs` só em contador dentro de selo; `--fs-3xl` só no login. — ADS (a
  escala de app usa 12, 14, 16, 20 e 24 px)
- **H2** Pesos só 400 (texto), 500 (componente, texto ao lado de ícone) e 600 (títulos). Destaque se faz com tamanho e
  peso dos títulos, não com negrito no meio do texto. — ADS
- **H3** Um `h1` por página e níveis sem pular (`h1` → `h2` → `h3`). — ADS
- **H4** Texto secundário em `--text-muted` (contraste 5,6:1 no fundo da página, 6,2:1 no branco). `--text-soft` tem
  contraste 3:1: só para texto de 24 px ou mais, ícone decorativo ou item desabilitado. — ADS (4,5:1 abaixo de 24 px)
- **H5** Ícone de 16 px por padrão; 20 px no menu lateral; 12 px só em seta, validação e selo. Ícone acompanha texto sempre que couber. — ADS
- **H6** Selo de status em caixa normal ("Em andamento"), nunca em maiúsculas, com até 200 px e reticências depois. — ADS (lozenge)

## 4. Espaçamento

- **E1** Espaço só na escala 4 · 8 · 12 · 16 · 24 · 32 · 48 px (2 px só para fio e ajuste de borda). 6, 10, 14 e 18 px,
  que ainda aparecem no CSS, não entram em regra nova; regra mexida sai deles. — ADS (base de 8 px: tokens 4, 8, 12, 16, 24, 32, 48)
- **E2** Usos de cada degrau. — ADS
  - 4 a 8 px: ícone e texto, dentro de selo e de célula, entre botões de um grupo, título e linha de baixo.
  - 12 a 16 px: dentro de cartão e de painel, entre campos, avatar e texto.
  - 24 a 32 px: entre seções da página e do topo da página até o cabeçalho.
- **E3** Agrupe pela distância antes de pôr borda: o que é do mesmo grupo fica mais perto do que o resto. Linha
  divisória só entre itens de uma lista ou onde a rolagem corta o conteúdo. — ADS; Linear (estrutura "sugerida, não desenhada")
- **E4** Classe de espaço nova em `utilities.css` só com valor da escala do E1. — casa

## 5. Superfícies, bordas e cantos

- **S1** Quatro níveis de superfície. — ADS (Jira/Trello)
  - Rebaixada (`--surface-soft`): fundo de coluna do quadro.
  - Normal (`--surface` com borda `--border`): painel, cartão parado, tabela. Sem sombra.
  - Elevada (`--surface` + `--shadow-card`): só o que se arrasta, como o cartão do quadro.
  - Sobreposta (`--surface-pop` + `--shadow-pop`): janela, menu, seletor aberto e cartão sendo arrastado.
- **S2** Cantos: `--radius-xs` em selo e etiqueta; `--radius-sm` em botão, campo e item de menu; `--radius` em cartão,
  painel, janela e coluna; `--radius-pill` em chip e contador; 50% em avatar. — ADS (4 / 6 / 8–12 px / redondo)
- **S3** Passar o mouse muda a cor da superfície (`--surface-hover` em linha de tabela, `--hover` no resto), não a
  borda nem a sombra. — ADS

## 6. Cor

- **C1** Uma cor de ação (`--accent`). Verde, azul, laranja, roxo e vermelho só com significado: status, aviso, erro. —
  ADS; Linear (interface neutra, cor só na ação e no status)
  - Exceção: etiqueta, setor e programa usam a cor que o núcleo escolheu (a paleta de `PROGRAM_COLORS`), sempre com o
    nome escrito ao lado; no chip, a cor vem da variável `--label`. — Trello, Linear, Notion (etiquetas coloridas)
- **C2** Vermelho (`--danger`) só para problema: atraso, erro, exclusão. — Trello, Linear, ADS
- **C3** Cor de status fixa, igual em selo, bolinha de coluna e lista: Não iniciada cinza, Em andamento azul,
  Concluída verde. — Jira (categorias de status com cor fixa), ADS
- **C4** Bloqueada é roxo (`--st-blocked-*`), não vermelho. — casa (o ADS usaria vermelho, mas aqui o vermelho já marca
  atraso, e uma tarefa bloqueada e atrasada ficaria com dois vermelhos sem distinção)
- **C5** Prazo: cinza quando falta mais de um dia; laranja (`--warning`) quando é hoje ou amanhã; vermelho quando passou.
  A cor vem sempre com texto ("hoje", "atrasada há 3 dias"), nunca sozinha. — Trello, Linear; ADS (não usar só cor)

- **C6** Os cinzas têm um pouco do verde da marca (tokens do `base.css`), nunca cinza azulado solto. — casa
- **C7** Toda tela funciona no claro e no escuro. Confira os dois antes de dar por pronta. — ADS, Linear, Notion
  - No escuro, quanto mais perto da pessoa, mais claro: página (`--bg`), cartão (`--surface`), janela e menu
    (`--surface-pop`). A sombra quase não aparece; é o fundo que separa.
  - Texto em cima da cor cheia: `--on-accent` na cor de ação e nas de status, `--on-alert` no vermelho e no laranja.
    `--on-dark` só no que é escuro nos dois temas (painel verde, aviso de baixo, visualizador de fotos).
  - Mouse em cima: `--hover`, um véu que serve em qualquer fundo.
  - Cor escolhida pelo núcleo (etiqueta, setor, programa) em texto ou ícone: misturada com `--text` por `--label-ink`
    ou `--tone-ink`, nunca pura.
  - Logo e pino do mapa ficam sobre `--paper`, branco nos dois temas.

## 7. Quadro kanban

- **Q1** As colunas são os quatro status, sempre visíveis, mesmo vazias. Cabeçalho: bolinha da cor do status, nome e
  contagem. — Notion, Linear, Trello (contagem no cabeçalho); casa (colunas fixas: o quadro é o mapa do fluxo)
- **Q2** Coluna vazia mostra uma linha curta em `--text-muted` dentro dela ("Nenhuma tarefa"). Ao arrastar para uma
  coluna vazia, o fundo dela se destaca (sem linha de inserção). — casa (texto); ADS (destaque)
- **Q3** Ordem do cartão: título primeiro; depois onde fica (projeto ou setor) e, numa linha, as etiquetas; no rodapé,
  responsável à esquerda e prazo à direita. A descrição nunca aparece no cartão. — Jira (título no topo, responsável
  embaixo); Linear (sem descrição); Trello (etiquetas embaixo do título)
- **Q4** Além do título, no máximo três informações fixas (onde fica, responsável, prazo), mais as etiquetas (até três
  e "+N", `TagChips`) e os selos de exceção (Urgente, Bloqueada com o motivo). — Jira (até 3 campos extras no cartão);
  ADS (prévia de arraste com até 3 informações); casa (etiquetas cortadas em três)
- **Q5** Contadores (checklist 2/4, comentários, anexos) só aparecem quando são maiores que zero. — Trello
- **Q6** Título do cartão quebra em até 3 linhas e corta com reticências; o texto inteiro fica no `title`. — casa (nenhum dos cinco documenta)
- **Q7** A coluna Concluídas mostra só as dos últimos `DONE_DAYS` (30) dias. — Jira (esconde concluídas após 1–4 semanas); Linear (arquiva sozinho); Asana
- **Q8** Arrastar entre colunas muda o status. — Jira, Trello, Linear, Asana, Notion
  - O cartão muda de coluna na hora e o pedido vai depois; se falhar, volta e avisa.
  - Enquanto arrasta, o original fica a 40% de opacidade, a prévia não gira e só as colunas que aceitam o cartão se destacam.
  - ADS (atualizar na hora e salvar depois, opacidade e destaque)
- **Q9** Todo cartão tem um jeito de mudar o status sem arrastar (seletor de status), obrigatório no celular e no
  teclado. — ADS (alternativa ao arraste); Jira (apps de celular: status pelo item)
- **Q10** Criação rápida no fim de cada coluna. — Trello, Jira, Linear
  - "+ Adicionar tarefa" abre um campo só de título; Enter cria, Esc cancela.
  - A tarefa nasce no status da coluna.
  - O campo continua aberto para a próxima.
- **Q11** No celular, uma coluna por tela, com rolagem lateral que encaixa; segurar o cartão antes de arrastar. — Jira (Android); Trello

## 8. Listas e tabelas

- **L1** Linha de tarefa: caixa de concluir à esquerda, título, e os metadados à direita em colunas alinhadas
  (responsável, prazo). — Asana (concluir à esquerda); Notion (propriedades à direita); Linear
- **L2** Grupos com cabeçalho que recolhe e mostra a contagem. — Linear, Notion, Asana
- **L3** Ordem padrão: atrasadas primeiro, depois por prazo, sem prazo no fim; concluídas por último. — Linear (concluídas e
  sem prioridade por último)
- **L4** Concluídas ficam fora da lista padrão e aparecem pelo filtro. A recém-concluída fica riscada no lugar com
  "Desfazer" até a pessoa sair da tela. — Asana (filtro Incompletas; concluída some ou fica acinzentada)
- **L5** Na linha e no cartão só se muda o que é de um toque: concluir, status e, pelo menu "⋯" (`TaskQuickMenu`),
  responsável, prazo, urgência e arquivar, sempre com "Desfazer". O resto se edita abrindo o item. — Trello (edição
  rápida do cartão), Linear (menu de contexto); casa (NN/g: edição dentro da tabela só em tabela estreita)
- **L6** Passar o mouse destaca a linha inteira, e a linha inteira abre o item. — casa (NN/g: destaque da linha); ADS (S3)
- **L7** Cabeçalho de tabela fica preso no topo quando a tabela passa de uma tela. — casa (NN/g; os cinco não documentam)
- **L8** Grupo grande mostra os primeiros itens e "Mostrar mais N" no fim; nada de paginação numerada. — Notion (carregar mais)
- **L9** No celular, tabela vira cartões (`table--cards` / `cell--*`). — casa (regra já existente do projeto)

## 9. Filtros e visões

- **F1** Filtro mora na barra de ferramentas acima do conteúdo, nunca num bloco à parte nem numa coluna lateral. — Jira,
  Trello, Linear, Asana, Notion
- **F2** Cada filtro ligado vira uma etiqueta com × logo abaixo da barra; com 2 ou mais, aparece "Limpar tudo". — Jira,
  Trello; casa (Baymard)
- **F3** O botão "Filtros" mostra quantos estão ligados e muda de aparência quando há algum. — Asana (botão fica azul com filtro ativo)
- **F4** Atalho de um clique para "Minhas" (o que é de quem está logado), sempre à mostra. — Jira, Trello, Asana
- **F5** Busca, filtros, visão e aba ficam na URL: o link copiado reabre a mesma tela. — Linear; Trello e Jira (filtro persiste)
- **F6** Campo de busca tem lupa e rótulo acessível; o texto de exemplo diz o que é buscado ("Buscar tarefa ou projeto").
  No computador, o resultado atualiza enquanto digita, com espera de 300 ms. — ADS; casa (NN/g)
- **F7** Lista | Quadro é um controle segmentado no canto direito da barra, com o mesmo filtro nas duas visões. O
  calendário não é visão de Tarefas: é a Agenda (ícone do topo), que junta os prazos das tarefas e as datas dos projetos. —
  Jira, Trello, Linear, Asana, Notion (várias visões dos mesmos dados); casa (controle segmentado, já usado no projeto;
  Agenda à parte porque mistura tarefas e projetos)
- **F8** No celular, os filtros abrem num painel (`FilterSheet`) com o botão "Ver N resultados". — Trello (celular); casa (NN/g)

## 10. Formulários e edição

- **FO1** Criar pede o mínimo: só o título é obrigatório; o resto vem com padrão sensato e se ajusta depois. — Linear
  (título e status), Jira (criação rápida), Trello
- **FO2** O contexto preenche o formulário: dentro do projeto, o projeto vem fixo; com filtro ligado, os valores do
  filtro vêm escolhidos. — Jira, Linear
- **FO3** Uma coluna. Dois campos lado a lado só quando são um par curto (responsável e prazo, cidade e UF). — ADS (uma coluna); casa (exceção)
- **FO4** Rótulo acima do campo, como substantivo ("Prazo"). O texto de exemplo nunca substitui o rótulo. — ADS
- **FO5** Obrigatório leva asterisco depois do rótulo (`Field required`). Opcional não ganha marca: se o campo é
  opcional e raro, ele sai da criação e fica para a edição. — ADS
- **FO6** Dica embaixo do campo só onde a pessoa costuma errar, com no máximo uma linha e sem repetir o rótulo. — ADS (texto de ajuda); Linear (menos ruído)
- **FO7** O erro aparece no lugar da dica, embaixo do campo, com a borda vermelha, e some quando a pessoa corrige. Nunca
  desabilite o botão de enviar: deixe clicar e diga o que falta. — ADS
  - O `Field`, o `Alert kind="error"` e o `notifyError` já são lidos em voz alta por leitor de tela (`role="alert"`).
    Erro desenhado à mão leva o `role` também. — casa (WCAG 4.1.3)
- **FO8** O foco vai para o primeiro campo quando a janela ou a página abre. — ADS
- **FO9** Em criação repetitiva, a caixa "Criar outra em seguida" mantém a janela aberta. — Jira, Linear
- **FO10** O que foi digitado não se perde: fechar com texto pergunta antes (`guardChanges`) e texto longo vira rascunho
  no aparelho (`utils/drafts.ts`). — Linear (rascunho), Jira (rascunho guardado ao clicar fora)
- **FO11** Edição no lugar, no item aberto. — ADS (inline edit)
  - Clicar no valor troca a leitura pelo campo.
  - Enter salva, Esc cancela, e ✓ e ✕ ficam visíveis ao lado.
  - A letra é a mesma nos dois estados.
  - Texto longo não fecha ao clicar fora.
  - Nunca use edição no lugar dentro de um formulário com botão Salvar.

## 11. Janelas

- **J1** Três larguras: estreita, cerca de 400 px (confirmação); padrão, cerca de 600 px (formulário); larga, de 800 a
  968 px (item aberto). — ADS (400 / 600 / 800 / 968 px)
- **J2** Partes da janela: cabeçalho com título e ×; corpo que rola; rodapé fixo com as ações à direita, a principal por
  último. — ADS
- **J3** Fecha com ×, Esc e clique fora; com texto digitado, pergunta antes. — ADS; casa (`guardChanges`)
- **J4** Janela é para tarefa curta e focada. Fluxo com etapas, tabela grande ou algo que exige consultar outra tela
  vira página. — ADS
- **J5** Nunca abra uma janela de dentro de outra. A única exceção é a confirmação curta de uma ação destrutiva; o resto
  (motivo do bloqueio, escolha de pessoa) se resolve dentro da própria janela. — ADS (regra); casa (exceção)
- **J6** Confirmação só para o que não se desfaz. O que se desfaz acontece na hora e oferece "Desfazer" (R3). — Linear, Asana, Notion
- **J7** A confirmação diz o que vai acontecer com o nome do item ("'Casa 2' sai do projeto, com o checklist"), e os
  botões têm verbo ("Excluir tarefa" / "Cancelar"). Nunca Sim/Não. — ADS; casa (NN/g)
- **J8** Excluir projeto ou programa (que leva muita coisa junto) pede para digitar o nome; antes de excluir, ofereça
  arquivar. — Jira (digitar para excluir; oferece arquivar), Trello (arquivar antes de excluir)

## 12. Vazio, carregando e erro

- **V1** Estado vazio: título curto sem ponto final (obrigatório), uma ou duas frases dizendo por que está vazio e o que
  fazer, e no máximo um botão, começando por verbo. Use `EmptyState` com `action`. — ADS
- **V2** Três vazios diferentes. — ADS (primeiro uso, tudo feito, sem resultado); casa (botão "Limpar filtros")
  - Nada ainda: ensina e oferece criar ("Nova tarefa").
  - Sem resultado com estes filtros: tom neutro e o botão "Limpar filtros".
  - Tudo feito: comemora, sem botão.
- **V3** Nunca mostre "nenhum registro" enquanto carrega. — ADS (esqueleto); casa (NN/g)
- **V4** Carregando. — ADS (spinner e esqueleto)
  - Nada antes de 1 s.
  - Lista ou página inteira: esqueleto no formato do conteúdo, que não pula quando chega.
  - Pedaço que atualiza: `Loading` só nele, e um por tela.
  - Botão enviando: `loading`, que troca o texto pelo giro e bloqueia o clique.
- **V5** Erro de carregamento aparece no lugar do conteúdo, não em aviso de rodapé: o que houve e o que fazer em uma ou
  duas frases, com "Tentar de novo" (`LoadError`). — ADS (mensagem na seção afetada)
- **V6** Texto de erro sem culpar a pessoa, sem jargão, sem "por favor" nem "desculpe". A causa só quando é conhecida;
  a saída mais provável primeiro. — ADS

## 13. Retorno das ações

- **R1** O aviso de rodapé confirma o que aconteceu em poucas palavras, sem "com sucesso" e sem exclamação ("Tarefa
  criada"). Instrução de próximo passo não vai no aviso. — ADS
- **R2** Aviso com "Desfazer" fica pelo menos 8 s. Erro que impede o trabalho não some sozinho. — ADS (8 s no mínimo; erro crítico não se fecha sozinho)
- **R3** Ação que se desfaz (concluir, mudar status, tirar item do checklist, arquivar) acontece na hora com "Desfazer",
  sem perguntar antes. — Linear, Asana, Notion
- **R4** A tela muda na hora e volta, com aviso, se o servidor recusar. — ADS (atualizar antes de salvar); casa (padrão do projeto)
- **R5** Antes de excluir de vez, prefira arquivar ou esconder quando o domínio permite. — Trello, Jira, Linear, Asana, Notion

## 14. Botões e ações

- **B1** Os quatro tipos do `Button` e quando usar cada um. — ADS
  - `primary`: no máximo um por área (cabeçalho, janela, painel).
  - `default`: as demais ações.
  - `ghost`: ação secundária em barra ou grupo.
  - `danger`: só a confirmação final de algo destrutivo.
- **B2** Rótulo é verbo com objeto, curto e sem pontuação ("Gerar PDF", "Criar tarefa"); na janela, o mesmo verbo do
  título. — ADS
- **B3** Ações secundárias e destrutivas ficam no menu "⋯" (`Menu`), com "Excluir" por último e em vermelho. — Jira,
  Notion, Linear; casa (ordem)
- **B4** Botão só de ícone tem `aria-label` e `title` com o objeto ("Excluir registro"), e só existe quando o ícone é
  óbvio. Se escolher o ícone leva mais de 5 segundos, use texto. — ADS
- **B5** Evite botão desabilitado. Se precisar, diga ao lado por que está desabilitado; não esconda o motivo em tooltip. — ADS
- **B6** Botão faz uma ação; link leva a outra tela. — ADS
- **B7** Altura: botão e campo com 32 px no computador (pequeno com 28 px) e 44 px no celular. — ADS (32 px); casa (44 px de toque)

## 15. Densidade

- **D1** Campo vazio e opcional não aparece no item aberto: fica em "Mais campos" e sobe quando ganha valor. — Jira, Linear
- **D2** Para olhar um item não é preciso sair da lista (P7). — Linear (peek), Notion (side peek), Asana (painel)
- **D3** Densidade se ajusta no espaço, nunca na letra: o título de linha e de cartão fica em `--fs-md`. — Asana (modo
  compacto não diminui a letra)
- **D4** Título quebra linha em vez de cortar sempre que couber; corte com reticências só em lista densa e no cartão (Q6),
  com o texto inteiro no `title`. — ADS (evitar truncar)
- **D5** Explicação longa não fica na tela: vai para a Ajuda (`pages/HelpPage.tsx`) ou para um "Como funciona" fechado
  que abre no clique. — Linear (menos ruído); casa

- **D6** Resumo é frase, com link no número, e não uma faixa de números grandes, quando são até três valores e a maioria
  costuma ser zero. O conteúdo da obra (o que a equipe escreveu, a foto) vem antes de porcentagem e selo. O andamento
  de um projeto se mostra pelas tarefas (`StepStrip`), com a situação escrita embaixo. — casa (Início)

## 16. Celular

- **M1** Alvo de toque com pelo menos 44 × 44 px. Campo com letra de 16 px e 44 px de altura (letra menor faz o iPhone
  ampliar a tela). — casa (regra já existente; Apple)
- **M2** Janela de conteúdo ou de formulário ocupa a tela toda, e o "voltar" do aparelho fecha (o `Modal` faz sozinho;
  quem já põe o item no endereço, como `?tarefa=id`, passa `history={false}`). A confirmação (estreita) continua
  pequena. — casa (NN/g: janela de tela cheia no celular)
- **M3** Toda tela é conferida em 375 px de largura antes de ser entregue. — casa

## 17. Antes de entregar uma tela

- [ ] Cabeçalho na ordem do P2 e no máximo um botão `primary` por área (B1).
- [ ] Nenhum espaço, tamanho de letra, canto ou cor fora dos tokens e da escala (E1, H1, S2, C1).
- [ ] Vazio, carregando, erro e "sem resultado" desenhados (V1–V5).
- [ ] Ação reversível com "Desfazer"; confirmação só no que não se desfaz (R3, J6).
- [ ] Teclado: Tab chega em tudo, Esc fecha, Enter confirma; ícone sozinho tem `aria-label` (B4).
- [ ] Conferida em 1280 px e em 375 px (M3), no claro e no escuro (C7), e a resposta da Ajuda ainda bate com a tela.

## Onde o código de hoje ainda não segue estas regras

Ao mexer numa destas partes, traga-a para a regra; não copie o desvio para tela nova.

- Espaços de 6, 10, 14 e 18 px em vários arquivos de `styles/` (E1).
- `.panel` tem sombra e `.panel__body` usa 18 px de espaço interno (S1, E1).
- Quase nenhum `EmptyState` usa `action` (só o da aba Tarefas do projeto) (V1, V2).
- Bloquear abre `BlockActivityDialog` por cima da tarefa aberta (J5).
- `--text-soft` aparece em texto pequeno que precisa ser lido (H4).
