import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { IconChevronDown } from '../components/ui/Icons';
import { useAuth } from '../context/AuthContext';

interface HelpTopic {
  question: string;
  answer: ReactNode;
}

interface HelpSection {
  title: string;
  topics: HelpTopic[];
  /** So aparece para a coordenacao (coordenadores e administradores). */
  manageOnly?: boolean;
  /** So aparece para quem faz parte da gestao nacional. */
  nationalOnly?: boolean;
}

// Criterio: so o que nao da para descobrir olhando a tela (onde fica, o que nao e obvio). Botao com o mesmo nome da
// pergunta na tela obvia nao vira pergunta; detalhe que a propria janela explica tambem nao.
const SECTIONS: HelpSection[] = [
  {
    title: 'Primeiros passos',
    topics: [
      {
        question: 'Como uso pelo celular?',
        answer: (
          <>
            <p>
              A barra de baixo leva a <strong>Início</strong>, <strong>Projetos</strong>, <strong>Tarefas</strong> e{' '}
              <strong>+ Criar</strong> (nova tarefa ou registro de andamento); o resto do menu abre nas três linhas, no
              canto de cima. As janelas ocupam a tela toda, e o <strong>voltar</strong> do aparelho fecha a janela aberta.
              Para ter o ícone <strong>CtrlESF</strong> na tela, como um aplicativo:
            </p>
            <ul>
              <li>
                <strong>iPhone:</strong> no Safari, <strong>Compartilhar</strong> (o quadrado com a seta) e{' '}
                <strong>Adicionar à Tela de Início</strong>.
              </li>
              <li>
                <strong>Android:</strong> no Chrome, os três pontinhos e <strong>Instalar app</strong> (ou{' '}
                <strong>Adicionar à tela inicial</strong>).
              </li>
            </ul>
          </>
        )
      },
      {
        question: 'Como mudo para o modo escuro?',
        answer: (
          <p>
            Na sua foto, no canto de cima, em <strong>Tema</strong>: <strong>Claro</strong>, <strong>Escuro</strong> ou{' '}
            <strong>Do aparelho</strong>, que acompanha o seu celular ou computador. Vale só para o aparelho em que você
            escolheu.
          </p>
        )
      },
      {
        question: 'Dá para usar sem internet?',
        answer: (
          <p>
            Para consultar, sim: o que você abriu com internet, e os seus projetos, fica guardado no aparelho. Para
            salvar, precisa de internet. Antes de ir a campo, abra a plataforma com internet. Quando sai uma versão
            nova da plataforma, aparece uma faixa no topo com <strong>Atualizar</strong>: toque quando terminar o que está
            fazendo.
          </p>
        )
      },
      {
        question: 'Como encontro um projeto, uma tarefa ou uma pessoa?',
        answer: (
          <p>
            Na busca do topo (no celular, a lupa). No computador, <strong>/</strong> ou <strong>Ctrl K</strong> leva
            direto para ela.
          </p>
        )
      }
    ]
  },
  {
    title: 'Tarefas',
    topics: [
      {
        question: 'Onde vejo as minhas tarefas?',
        answer: (
          <p>
            No Início, em <strong>Para fazer</strong>, e na tela <strong>Tarefas</strong>, com{' '}
            <strong>Minhas</strong> marcado. Os itens de checklist que estão com você (em tarefas de outras pessoas
            também) aparecem na mesma lista do Início.
          </p>
        )
      },
      {
        question: 'Como crio uma tarefa de qualquer tela?',
        answer: (
          <p>
            No computador, <strong>Nova tarefa</strong> fica no topo de todas as telas, e a tecla <strong>C</strong> faz
            o mesmo. No celular, toque no <strong>+</strong> da barra de baixo e escolha <strong>Nova tarefa</strong>.
            Aberta de dentro de um projeto, a tarefa já nasce nele; na tela Tarefas, com os filtros ligados.
          </p>
        )
      },
      {
        question: 'Posso criar uma tarefa que não é de projeto?',
        answer: (
          <p>
            Sim. Abra <strong>Nova tarefa</strong> e deixe o{' '}
            <strong>Projeto</strong> em <strong>Sem projeto</strong>: a tarefa fica só no <strong>Setor</strong> (a pauta da reunião, o post da Comunicação, a
            prestação de contas). Sem escolher o setor, ela vai para o seu. Só o título é obrigatório. Para ver as tarefas
            de um setor, use <strong>Filtros</strong> › <strong>Setor</strong>. A tarefa pode ganhar ou trocar de projeto
            depois: abra a tarefa e mude o <strong>Projeto</strong> (o setor continua o mesmo). A lista de setores do núcleo fica em{' '}
            <strong>Configurações › Setores</strong> (coordenação).
          </p>
        )
      },
      {
        question: 'Como concluo uma tarefa?',
        answer: (
          <p>
            Marque a caixinha ao lado dela, ou abra a tarefa e toque em <strong>Concluir</strong>, no topo da coluna da
            direita. Marcou sem querer? <strong>Desfazer</strong>, ao lado, volta como estava. Para outro status, como{' '}
            <strong>Bloqueada</strong>, abra a tarefa e troque o status. Tarefa sem responsável que você vai fazer? Toque
            em <strong>Assumir</strong>, no lugar do responsável, na lista, no quadro ou na própria tarefa.
          </p>
        )
      },
      {
        question: 'Como mudo uma tarefa?',
        answer: (
          <p>
            Abra a tarefa. Clique no título ou na descrição para mudar ali mesmo (<strong>Enter</strong> salva,{' '}
            <strong>Esc</strong> cancela). Responsável, prazo, projeto, setor, etiquetas e prioridade ficam na
            coluna da direita: clique no valor, escolha o novo, e ele salva na hora: a tarefa urgente aparece em destaque nas listas e no quadro. Sem abrir,
            o <strong>⋯</strong> de cada linha e de cada cartão muda o responsável, o prazo e o urgente, ou arquiva; o
            aviso de baixo tem <strong>Desfazer</strong>. Dentro da tarefa, o menu <strong>⋯</strong> tem{' '}
            <strong>Copiar link</strong> (o link abre a mesma tarefa) e <strong>Arquivar tarefa</strong>.
          </p>
        )
      },
      {
        question: 'Como uso as etiquetas?',
        answer: (
          <p>
            Na tarefa aberta (ou em <strong>Editar projeto</strong>), toque em <strong>Etiquetas</strong>: abre a lista
            do núcleo, e cada toque põe ou tira uma. Para uma nova, digite o nome na busca e toque em{' '}
            <strong>Criar</strong>, com a cor que quiser. Uma tarefa ou um projeto pode ter
            várias (Visita, Compras, Mutirão…), e elas aparecem nas listas e nos cartões. Para ver só as de uma etiqueta,
            use <strong>Filtros</strong> › <strong>Etiqueta</strong> em Tarefas e Projetos, ou o seletor da Agenda.
            Para renomear, trocar a cor ou excluir, toque no lápis ao lado da etiqueta: excluir tira a etiqueta de tudo, sem apagar tarefas nem projetos.
          </p>
        )
      },
      {
        question: 'Arquivei uma tarefa. Como recupero?',
        answer: (
          <p>
            Logo depois, toque em <strong>Desfazer</strong> no aviso de baixo. Mais tarde, em <strong>Tarefas</strong>,
            abra <strong>Filtros</strong> › <strong>Situação</strong> › <strong>Arquivadas</strong> e toque em{' '}
            <strong>Restaurar</strong>: a tarefa volta como estava. A tarefa arquivada sai do quadro, do Início e das
            contas do projeto. Só a coordenação exclui de vez, e só uma tarefa arquivada.
          </p>
        )
      },
      {
        question: 'O que mudou numa tarefa, e quem mudou?',
        answer: (
          <p>
            Abra a tarefa e, em <strong>Atividade</strong>, ligue <strong>Mostrar detalhes</strong>: as mudanças (status,
            responsável, prazo, checklist, anexos) entram entre os comentários, com quem fez e quando. Quem criou a tarefa
            aparece no fim da coluna da direita.
          </p>
        )
      },
      {
        question: 'Como divido uma tarefa em passos com responsável?',
        answer: (
          <p>
            No <strong>Checklist</strong> da tarefa, o <strong>⋯</strong> de cada item tem{' '}
            <strong>Responsável e prazo</strong> (a pessoa recebe um aviso e vê o item no Início),{' '}
            <strong>Virar tarefa</strong> (quando o passo cresceu) e a troca de ordem; no computador, também dá para
            arrastar o item pela alça.
          </p>
        )
      },
      {
        question: 'Como uso o quadro de tarefas?',
        answer: (
          <p>
            Em <strong>Tarefas</strong>, escolha <strong>Quadro</strong>. Arraste um cartão para outra coluna para mudar
            o status (no celular, segure o cartão antes de arrastar ou use o selo de status dele). Clique no cartão para
            abrir a tarefa. Para criar várias de uma vez, toque em <strong>Adicionar tarefa</strong> no fim de{' '}
            <strong>Não iniciadas</strong> ou <strong>Em andamento</strong>, digite o título e aperte{' '}
            <strong>Enter</strong>: a tarefa entra nessa coluna, com o projeto e o responsável do filtro ligado (em{' '}
            <strong>Minhas</strong>, fica com você). Em Bloqueadas não há, porque bloquear pede o motivo.
          </p>
        )
      },
      {
        question: 'Como vejo os prazos e as datas dos projetos num calendário?',
        answer: (
          <p>
            Toque no ícone de calendário no topo, ao lado do sininho: abre a <strong>Agenda</strong>, por mês ou por
            semana. Cada tarefa aparece no dia do prazo, e cada projeto aberto no dia em que começa e no dia previsto
            para terminar (em vermelho, se passou). Em <strong>Minhas</strong>, só o que é seu; escolhendo uma etiqueta
            (Visita, por exemplo), só as tarefas e os projetos com ela. Arraste
            uma tarefa para outro dia para mudar a data (no celular, segure antes de arrastar); as sem prazo ficam
            embaixo, prontas para ganhar um dia. O <strong>+</strong> de um dia cria uma tarefa com aquele prazo. As
            datas do projeto mudam em <strong>Editar projeto</strong>. No celular, o mês mostra quantas coisas há em
            cada dia: toque no dia para ver a lista. Para voltar à tela de onde veio, toque de novo no
            ícone do calendário ou no nome dela, acima do título.
          </p>
        )
      },
      {
        question: 'Onde estão as tarefas do projeto?',
        answer: (
          <p>
            A aba <strong>Tarefas</strong> do projeto mostra o resumo e os próximos prazos. Para mexer nelas, toque em{' '}
            <strong>Abrir no quadro</strong> ou <strong>Ver em lista</strong>: a tela Tarefas abre já filtrada pelo
            projeto, mesmo pausado, com o quadro e a lista.
          </p>
        )
      },
      {
        question: 'Como marco uma visita à obra ou à família?',
        answer: (
          <p>
            Crie a tarefa no projeto com a etiqueta <strong>Visita</strong>, o dia no <strong>Prazo</strong> e quem
            responde por ela no <strong>Responsável</strong>. O horário e quem vai junto ficam na descrição; quem vai
            junto toca em <strong>Seguir</strong> para receber os avisos da visita. Para ver todas as visitas, escolha a
            etiqueta Visita na Agenda ou nos filtros de Tarefas.
          </p>
        )
      },
      {
        question: 'Como chamo alguém num comentário?',
        answer: (
          <p>
            Digite <strong>@</strong> e escolha a pessoa. Ela recebe um aviso no sininho.
          </p>
        )
      }
    ]
  },
  {
    title: 'Projetos e andamento',
    topics: [
      {
        question: 'O que é a faixa colorida embaixo de cada projeto no Início?',
        answer: (
          <p>
            Cada trecho é uma tarefa do projeto: verde é concluída, azul é em andamento, roxo é bloqueada, vermelho é
            atrasada e cinza é não iniciada. Passe o mouse (ou toque) num trecho para ver o nome da tarefa. A linha
            embaixo diz quantas estão concluídas, o que está travado e o término previsto.
          </p>
        )
      },
      {
        question: 'Como registro o andamento de um projeto?',
        answer: (
          <p>
            Toque em <strong>Registrar</strong> ao lado do projeto, no diário do Início (no celular, também no{' '}
            <strong>+</strong> da barra de baixo), ou abra o projeto na aba <strong>Andamento</strong>.
            Toque na linha <strong>Registrar andamento…</strong>, escreva o que foi feito, anexe fotos se quiser e
            publique. Foi em outro dia? Toque em <strong>hoje</strong> e escolha "ontem" ou outra data. Para lançar suas
            horas do dia nas horas do projeto, toque em <strong>+ horas</strong>. Não registre dados sensíveis (saúde,
            religião, origem, opinião política) nem CPF, e fotos de pessoas só com autorização de uso de imagem. As fotos
            entram no relatório do projeto e, com o Google Drive do núcleo ligado, vão para "Outras fotos" lá. Se
            sair no meio, o texto fica guardado como rascunho neste aparelho (as fotos não) e volta quando você abrir
            o projeto de novo.
          </p>
        )
      },
      {
        question: 'Errei num registro. Dá para corrigir?',
        answer: (
          <p>
            Sim. No menu <strong>⋯</strong> do registro dá para editar, anexar fotos ou excluir.
          </p>
        )
      },
      {
        question: 'Onde ficam as fotos e os documentos do projeto?',
        answer: (
          <p>
            Na aba <strong>Arquivos</strong> do projeto, junto com as fotos dos registros. Ali também se muda a
            legenda, que aparece embaixo da foto no relatório. Se o núcleo ligou o Google Drive, cada foto e documento
            ganha também uma cópia na pasta do projeto: abra pelo link <strong>Pasta no Drive</strong>, no topo dele.
          </p>
        )
      },
      {
        question: 'Como gero um relatório?',
        answer: (
          <p>
            De um projeto: no topo dele, <strong>Gerar relatório</strong> (no celular, pode estar no{' '}
            <strong>⋯</strong>). De um programa inteiro: em Projetos, escolha o programa em <strong>Filtros</strong> e toque em{' '}
            <strong>Relatório do programa</strong>, embaixo dos números. Na tela <strong>Relatórios</strong>, escolha na
            barra de cima o programa, o período (no calendário: últimos 30 dias, 3, 6 ou 12 meses, ou{' '}
            <strong>Personalizado</strong>, com as datas que quiser) e o formato; marque os projetos na lista (os do
            programa já vêm marcados) e, no painel <strong>Seu relatório</strong>, à direita, escolha o que mais entra e
            toque em <strong>Gerar PDF</strong>. Entram os registros, fotos, tarefas e horas do período. O{' '}
            <strong>Resumo</strong> traz os números somados e uma tabela com os projetos, em poucas páginas; o{' '}
            <strong>Completo</strong> acrescenta um capítulo por projeto, com a linha do tempo e as fotos. O link da tela
            guarda o programa, o período e o formato: salve-o para repetir o relatório (com &quot;Trimestre&quot;, ele traz sempre os
            últimos 3 meses de quando for aberto). O PDF é montado
            em segundo plano: dá para continuar usando a plataforma, e o download começa sozinho quando fica pronto. Se
            você fechar a plataforma antes, o aviso chega no sininho, e o relatório fica em{' '}
            <strong>Gerados recentemente</strong>, na tela Relatórios, por 7 dias.
          </p>
        )
      },
      {
        question: 'Como concluo um projeto?',
        answer: (
          <p>
            No status do topo do projeto, escolha <strong>Concluído</strong>. A janela pede o dia em que terminou e os
            números finais dos indicadores: confira antes de confirmar, porque são eles que vão para o relatório e a
            soma nacional. Com o Google Drive do núcleo ligado, o relatório final em PDF vai sozinho para a pasta do
            projeto.
          </p>
        )
      }
    ]
  },
  {
    title: 'Avisos e sua conta',
    topics: [
      {
        question: 'Para que serve o sininho?',
        answer: (
          <p>
            Avisa o que envolve você: tarefas novas, vencendo ou atrasadas, itens de checklist para você, menções com @,
            comentários nas tarefas que você segue e entrada num projeto. Tocar no aviso leva ao lugar certo. Os
            lembretes de prazo chegam sozinhos, mesmo sem você abrir a plataforma; e-mail a plataforma não manda.
          </p>
        )
      },
      {
        question: 'Como acompanho uma tarefa ou um projeto que não é meu?',
        answer: (
          <p>
            Toque em <strong>Seguir</strong>: na tarefa, fica no topo, ao lado do <strong>⋯</strong>; no projeto, no topo (no celular,
            no <strong>⋯</strong>). Quem segue uma tarefa recebe os comentários, a conclusão, o bloqueio e o atraso dela;
            quem segue um projeto recebe as tarefas novas e as concluídas. Quem cria, comenta ou é responsável já segue a
            tarefa, e o responsável pelo projeto já segue o projeto. <strong>Seguindo</strong> desliga. Quem é responsável
            pela tarefa recebe os avisos dela enquanto estiver nela.
          </p>
        )
      },
      {
        question: 'Onde vejo meu perfil e minhas horas de voluntariado?',
        answer: (
          <p>
            Na sua foto, no canto de cima, escolha <strong>Meu perfil</strong>. Se a opção não aparecer, peça a um
            administrador para ligar o seu acesso ao seu cadastro de voluntário.
          </p>
        )
      },
      {
        question: 'Como lanço as horas que trabalhei num projeto?',
        answer: (
          <p>
            Ao registrar o andamento, preencha <strong>Suas horas hoje</strong>. Para outro dia, abra o projeto, aba{' '}
            <strong>Equipe</strong>, e use <strong>Lançar horas</strong>.
          </p>
        )
      },
      {
        question: 'Quem aparece na equipe de um projeto?',
        answer: (
          <p>
            Na aba <strong>Equipe</strong> do projeto: o responsável pelo projeto e quem recebe uma tarefa entram sozinhos.
            Quem foi vinculado ao projeto aparece também, cada um com a sua função.
          </p>
        )
      },
      {
        question: 'Como assino o termo de adesão?',
        answer: (
          <p>
            Em <strong>Ler e assinar</strong>, no aviso do Início (também em <strong>Minha conta</strong>). Depois de assinado, a via fica no seu perfil.
          </p>
        )
      },
      {
        question: 'Onde informo meu bairro e os horários em que estou livre?',
        answer: (
          <p>
            Em <strong>Minha conta</strong>, no painel <strong>Disponibilidade para visitas</strong>. Busque o seu
            bairro e escolha na lista (não achou? marque no mapa, perto de onde mora), diga como se desloca e marque os
            turnos livres da semana. A coordenação consulta isso para combinar quem vai a cada visita; só ela e você
            veem.
            Quando o horário mudar (no começo do semestre, por exemplo), atualize a grade.
          </p>
        )
      },
      {
        question: 'Como troco minha senha?',
        answer: (
          <p>
            Na sua foto, no canto de cima, escolha <strong>Minha conta</strong>. A senha nova precisa de ao menos 8
            caracteres, e nos outros aparelhos vai ser preciso entrar de novo: se alguém descobriu a sua senha, trocá-la
            tira essa pessoa na hora.
          </p>
        )
      },
      {
        question: 'Posso entrar com a minha conta Google?',
        answer: (
          <p>
            Se aparecer o botão <strong>Continuar com o Google</strong> na tela de entrada, sim: use a conta com o mesmo
            e-mail do seu cadastro, que precisa ser do Gmail ou de uma organização que usa o Google. Serve até no primeiro
            acesso, sem criar senha. O e-mail do cadastro é outro? Peça à coordenação para trocar. Ela também gera um link
            novo se a plataforma disser que o acesso está ligado a outra conta Google.
          </p>
        )
      },
      {
        question: 'Esqueci minha senha. E agora?',
        answer: (
          <p>
            Peça à coordenação do seu núcleo um link novo de acesso. Ele chega pelo WhatsApp ou por e-mail e, ao abrir,
            você cria uma senha nova.
          </p>
        )
      },
      {
        question: 'Dá para pedir coisas da plataforma ao Claude ou ao ChatGPT?',
        answer: (
          <>
            <p>
              Sim. Em <strong>Minha conta</strong> (ou <strong>Configurações</strong>, na coordenação), abra{' '}
              <strong>Conectar uma IA</strong> e copie o endereço. No Claude ou no ChatGPT, adicione um conector
              personalizado com ele: a plataforma pede seu login e você escolhe se a IA só consulta ou também grava. No
              Claude Code, crie uma chave na mesma tela e cole o comando que aparece.
            </p>
            <p>
              Depois é só pedir, por exemplo: "quais tarefas minhas estão atrasadas?", "tenho aviso novo?", "cria a tarefa
              Revisar os posts de janeiro na Comunicação, com o checklist de revisão e prazo sexta" ou "registra no projeto
              X: visita técnica hoje, 3 horas". A IA age como você, nunca exclui nada (no máximo arquiva uma tarefa, que dá
              para restaurar), não mexe no cadastro de projetos nem envia fotos, e o que ela gravar aparece no histórico
              como "via IA". Para desconectar, use a mesma tela.
            </p>
          </>
        )
      }
    ]
  },
  {
    title: 'Para a coordenação',
    manageOnly: true,
    topics: [
      {
        question: 'Como acompanho a organização?',
        answer: (
          <p>
            No Início, a frase do topo diz quantas tarefas do núcleo estão atrasadas ou bloqueadas e se há projeto
            parado; cada número abre a lista. <strong>Sem tarefa agora</strong> mostra quem pode ser chamado.
          </p>
        )
      },
      {
        question: 'O que são o programa e o modelo de projeto?',
        answer: (
          <p>
            O programa reúne projetos do mesmo tipo (ex.: banheiros, hortas). Em <strong>Projetos</strong>, escolha o
            programa em <strong>Filtros</strong> para ver os resultados somados. A coordenação cria um programa no menu{' '}
            <strong>⋯</strong>, ao lado de <strong>Novo projeto</strong>, e cuida dele em <strong>Editar programa</strong>. Em <strong>Sobre</strong> fica a ficha: o que o programa faz, o objetivo
            e para quem. Ela aparece na página pública, e a descrição e o objetivo de cada projeto novo já vêm
            preenchidos com ela. Em <strong>Parceiros</strong>, quem financia ou apoia: o nome e o papel saem na página
            pública e no PDF, e o contato fica só no núcleo. Em <strong>Modelo de projeto</strong>, as tarefas e os
            indicadores que todo projeto novo já recebe. Cada indicador do modelo pode ter a{' '}
            <strong>meta do programa</strong> (ex.: 55 banheiros, somando todos os projetos): a visão do programa, a
            página pública e o relatório mostram quanto já foi feito. O programa é opcional: um projeto que não se
            repete pode ficar em <strong>Sem programa</strong> (escolha no formulário do projeto; para ver só esses, escolha{' '}
            <strong>Sem programa</strong> no filtro de programa). O projeto sem programa tem <strong>Ícone e cor</strong>{' '}
            próprios, no mesmo formulário; quando ele entra num programa, passa a usar os do programa.
          </p>
        )
      },
      {
        question: 'Como mostro um programa a um parceiro ou financiador?',
        answer: (
          <p>
            Em <strong>Projetos</strong>, escolha o programa em <strong>Filtros</strong>, abra <strong>Página pública</strong>, use{' '}
            <strong>Gerar link</strong> e mande o link. Ele abre sem login, com os projetos, os resultados e os números
            da equipe, sem dados pessoais. O texto do topo é a ficha do programa, em{' '}
            <strong>Editar programa › Sobre</strong>. <strong>Desligar link</strong> faz ele parar de abrir.
          </p>
        )
      },
      {
        question: 'O que é um indicador nacional?',
        answer: (
          <p>
            É definido pela gestão nacional (ex.: Pessoas beneficiadas), vem em todo projeto e é somado entre os
            núcleos. Preencha quando tiver o número: em branco não conta como zero. Para algo só do seu projeto, use{' '}
            <strong>Novo indicador</strong> na aba Sobre.
          </p>
        )
      },
      {
        question: 'Alguém saiu do núcleo. O que faço?',
        answer: (
          <p>
            Edite o voluntário e mude a <strong>Situação</strong> para Inativo ou Ex-membro: a janela oferece desativar o
            acesso e deixar as tarefas dele sem responsável, para reatribuir. O acesso desativado para na hora, mesmo com
            a plataforma aberta. Para apagar os dados pessoais, a candidatura e o acesso, use{' '}
            <strong>Anonimizar dados</strong> no <strong>⋯</strong> da página dele.
          </p>
        )
      },
      {
        question: 'Como mudo os setores do núcleo?',
        answer: (
          <p>
            Em <strong>Configurações › Setores</strong> (coordenação): <strong>Novo setor</strong> cria, e o{' '}
            <strong>⋯</strong> de cada um renomeia, troca a cor ou exclui. Cada voluntário fica num setor (ou em nenhum),
            escolhido no cadastro dele, e cada tarefa sem projeto também. Excluir um setor deixa essas pessoas e tarefas
            sem setor; nada é apagado.
          </p>
        )
      },
      {
        question: 'Como cadastro um voluntário e dou acesso?',
        answer: (
          <p>
            Em <strong>Voluntários</strong>, <strong>Novo voluntário</strong> (com o dia em que a pessoa entrou no
            núcleo, para as horas contarem); a página dela abre em seguida: <strong>Dar acesso</strong>. Sai um link de primeiro acesso (vale 7 dias) para mandar por WhatsApp ou
            e-mail: a pessoa cria a senha (ou entra com o Google) e, ao entrar, assina o termo de adesão. Quem está sem termo aparece com um{' '}
            <strong>!</strong> laranja na foto. Se alguém esquecer a senha, use <strong>Gerar link de acesso</strong>{' '}
            na página do voluntário.
          </p>
        )
      },
      {
        question: 'Como dou acesso ao núcleo inteiro de uma vez?',
        answer: (
          <p>
            Cadastre os voluntários com o e-mail (ou importe a planilha) e, em{' '}
            <strong>Configurações › Acessos</strong>, abra <strong>Acesso em lote</strong>: escolha as pessoas e o
            perfil, e sai um link para cada uma, com os botões de WhatsApp e de copiar a mensagem. Mande cada link em
            conversa particular, nunca no grupo: quem abrir primeiro cria a senha. Quem não entrou em 7 dias continua na
            lista, para receber outro link.
          </p>
        )
      },
      {
        question: 'Quem vê os dados dos voluntários?',
        answer: (
          <p>
            Todos do núcleo veem nome, foto, contato, aniversário, setor, habilidades e projetos. As observações, o
            bairro, o deslocamento e os turnos livres só aparecem para a coordenação e para a própria pessoa. A{' '}
            <a href="/privacidade" target="_blank" rel="noreferrer">
              política de privacidade
            </a>{' '}
            diz o resto.
          </p>
        )
      },
      {
        question: 'Como recebo inscrições de novos voluntários?',
        answer: (
          <>
            <p>
              Em <strong>Candidaturas</strong>, copie o link de inscrição do núcleo e divulgue: ele fica aberto sempre,
              sem data de fim. <strong>Pausar</strong> desliga o link até você retomar, e <strong>Trocar o link</strong>{' '}
              (no <strong>⋯</strong>) faz o endereço antigo parar de funcionar. Ao enviar, a pessoa recebe um link
              próprio para acompanhar a etapa, ver o recado e a data da conversa e corrigir o contato; guarde o código
              (ESF-…) que ela informar para achá-la na busca.
            </p>
            <p>
              Na ficha, <strong>Onde encaixa</strong> mostra, em cada área, quanto das respostas combina com ela e por
              quê: é um ponto de partida para a conversa, não uma decisão, e a pessoa nunca vê. Em <strong>Compromisso</strong>,
              um Depende ou Não para ficar pelo menos 6 meses é o que vale conversar primeiro. Depois da conversa,{' '}
              <strong>Aprovar e criar cadastro</strong> cria o voluntário com o contato, os turnos e as habilidades
              (ou reativa quem já tinha o mesmo e-mail); o acesso à plataforma se dá depois, na página dele.
            </p>
          </>
        )
      },
      {
        question: 'Quem vê as candidaturas?',
        answer: (
          <p>
            Os administradores do núcleo e quem tiver a caixa <strong>Cuida das candidaturas de voluntários</strong>{' '}
            marcada em <strong>Configurações › Acessos</strong>. As candidaturas de quem não entrou têm os dados
            apagados 12 meses depois da última mudança de etapa, inclusive as que ficaram sem resposta.
          </p>
        )
      },
      {
        question: 'Quais são os perfis de acesso?',
        answer: (
          <p>
            <strong>Administrador</strong> tem acesso completo; <strong>coordenador</strong> gerencia projetos e dados;{' '}
            <strong>usuário</strong> participa e atualiza a execução. O acesso nasce do cadastro do voluntário, de onde
            vêm o nome e o e-mail (que é o login), e sai como um link em que a própria pessoa cria a senha. Para quem
            esqueceu a senha, gere um link novo.
          </p>
        )
      },
      {
        question: 'Como gero um certificado de voluntariado?',
        answer: (
          <p>
            Na página do voluntário, <strong>Gerar certificado</strong>: período completo, um período específico ou um
            projeto. Tudo vem preenchido e dá para ajustar.
          </p>
        )
      },
      {
        question: 'Como importo uma planilha?',
        answer: (
          <p>
            Em <strong>Configurações › Planilhas</strong> (administradores), baixe o <strong>modelo vazio</strong> (a
            aba Instruções explica cada coluna), preencha e envie. Antes de gravar aparece a conferência. A importação só
            cria registros novos: o que já existe não muda. Se você fechar a janela no meio da importação, ela termina
            do mesmo jeito, e o resumo aparece num aviso.
          </p>
        )
      },
      {
        question: 'Como ligo o Google Drive do núcleo?',
        answer: (
          <p>
            Em <strong>Configurações › Google Drive</strong> (administradores), siga os três passos da tela: criar um
            Drive compartilhado, adicionar a conta da plataforma como <strong>Gerente de conteúdo</strong> e colar o link
            da pasta. Cada programa e projeto em aberto ganha uma pasta lá, com cópia das fotos e documentos. Funciona num
            sentido só: o que for feito direto no Drive não volta para a plataforma.
          </p>
        )
      },
      {
        question: 'O que é o assistente do núcleo e como coloco ele para trabalhar?',
        answer: (
          <>
            <p>
              É uma conta que só uma IA usa, para um agente que trabalha sozinho: cria as tarefas da rotina, lembra os prazos
              e cobra nos comentários, com nome próprio ("Assistente ESF (IA)") em vez do seu. Ninguém entra na plataforma
              com ela.
            </p>
            <p>
              Um administrador cria em <strong>Configurações › Assistente</strong>, escolhe o nome, escreve as orientações (o
              que fazer e o que não fazer) e liga uma IA a ele: no Claude, adicione um conector com o endereço que aparece lá
              e, ao autorizar, escolha agir como o assistente. Quando ele trabalha é a IA que define: no Claude, uma tarefa
              agendada.
            </p>
            <p>
              Ele não exclui nada, não repete uma tarefa que já está em aberto e não cobra a mesma tarefa duas vezes no dia
              sem resposta. Para parar, desconecte a IA na mesma página.
            </p>
          </>
        )
      },
      {
        question: 'Como vejo as IAs conectadas no núcleo?',
        answer: (
          <p>
            Em <strong>Configurações › Conectar uma IA</strong>, os administradores veem as conexões de todos do núcleo,
            com o último uso, e podem desconectar qualquer uma. Desativar o acesso de alguém desconecta as IAs dessa
            pessoa.
          </p>
        )
      },
      {
        question: 'Quem mudou algo? Onde vejo o histórico?',
        answer: (
          <p>
            Em <strong>Configurações › Histórico</strong> ficam registrados quem criou, alterou ou excluiu algo na
            plataforma. Nos dados pessoais dos voluntários, o histórico só diz que houve mudança, sem guardar o valor.
          </p>
        )
      }
    ]
  }
];

const NATIONAL_SECTION: HelpSection = {
  title: 'Gestão nacional',
  nationalOnly: true,
  topics: [
    {
      question: 'O que a gestão nacional vê?',
      answer: (
        <p>
          Na área <strong>Nacional</strong>: os núcleos, quem administra cada um e o <strong>Painel</strong>, com os
          números de todos (no total e por núcleo, com os indicadores nacionais somados). Os dados de dentro dos
          núcleos ficam com cada núcleo: a gestão nacional vê só números.
        </p>
      )
    },
    {
      question: 'Como cadastro um núcleo novo?',
      answer: (
        <p>
          Em <strong>Nacional › Núcleos</strong>, <strong>Novo núcleo</strong>, com quem vai administrar. Essa pessoa
          recebe um link de primeiro acesso e, a partir daí, cuida do núcleo.
        </p>
      )
    },
    {
      question: 'E se quem administra um núcleo sair ou perder o acesso?',
      answer: (
        <p>
          No <strong>⋯</strong> do núcleo, <strong>Novo administrador</strong> inclui outra pessoa. Para quem perdeu o
          link ou a senha, a chave ao lado do nome gera um link novo.
        </p>
      )
    },
    {
      question: 'Para que servem os indicadores nacionais?',
      answer: (
        <p>
          Para somar o mesmo resultado em todos os núcleos, mesmo que cada um use outro nome. Em{' '}
          <strong>Nacional › Indicadores nacionais</strong> você define nome, unidade e como contar; arquivar tira das
          opções sem apagar o que já foi registrado.
        </p>
      )
    },
    {
      question: 'O que querem dizer "—" e "informado em 3 de 5 projetos" no painel?',
      answer: (
        <p>
          "—": nenhum projeto informou o número (em branco não conta como zero). "Informado em 3 de 5": a soma é só
          dos 3 que informaram. As horas do painel são estimadas (6 h por semana de cada voluntário ativo).
        </p>
      )
    },
    {
      question: 'Como incluo alguém na gestão nacional?',
      answer: (
        <p>
          Em <strong>Nacional › Pessoas da gestão nacional</strong>, <strong>Incluir pessoa</strong>. Se o e-mail já
          for login de alguém de um núcleo, a pessoa só ganha a permissão; se não, recebe um link de primeiro acesso.
        </p>
      )
    }
  ]
};

/** Ajuda: perguntas frequentes sobre o uso da plataforma (abre pelo menu da conta, no topo). */
export function HelpPage() {
  const { canManage, hasNucleo, isNational } = useAuth();
  // Conta so da gestao nacional nao tem nucleo: so as perguntas da gestao nacional.
  const sections = [...SECTIONS, NATIONAL_SECTION].filter((section) =>
    section.nationalOnly ? isNational : hasNucleo && (!section.manageOnly || canManage)
  );

  return (
    <div className="help">
      <div className="page-head">
        <div className="page-head__text">
          <h1>Ajuda</h1>
          <p className="page-head__desc">Como usar a plataforma no dia a dia. Toque numa pergunta para ver a resposta.</p>
        </div>
      </div>

      {sections.map((section) => (
        <section key={section.title} className="panel help__section">
          <div className="panel__head">
            <h2>{section.title}</h2>
          </div>
          <div>
            {section.topics.map((topic) => (
              <details key={topic.question} className="help__item">
                <summary>
                  <span>{topic.question}</span>
                  <IconChevronDown size={16} className="help__chevron" />
                </summary>
                <div className="help__answer">{topic.answer}</div>
              </details>
            ))}
          </div>
        </section>
      ))}

      <p className="help__footer">
        Não achou o que procurava? Fale com a coordenação do seu projeto. Para saber como os seus dados são usados, veja
        a <Link to="/privacidade">política de privacidade</Link>.
      </p>
    </div>
  );
}
