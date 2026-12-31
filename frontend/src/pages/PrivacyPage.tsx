import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { organizationApi } from '../api/endpoints';
import { useAuth } from '../context/AuthContext';
import type { OrganizationContact } from '../types/api';
import { useLatestRequest } from '../utils/useLatestRequest';

/**
 * Versao do texto abaixo. Ao mudar o conteudo, atualize tambem PrivacyTerms.CurrentVersion na API: todos
 * recebem o pedido de aceite de novo.
 */
export const PRIVACY_VERSION_LABEL = '26 de dezembro de 2026';

/** Politica de privacidade e termos de uso, abertos a qualquer pessoa (link na tela de login). */
export function PrivacyPage() {
  const { user } = useAuth();
  const [nucleos, setNucleos] = useState<OrganizationContact[]>([]);
  const ownNucleo = Boolean(user?.organizationId);
  const startRequest = useLatestRequest();

  // Quem entrou ve o proprio nucleo; sem login (ou na conta so nacional), o contato de todos. A sessao chega depois do
  // primeiro desenho: a tela pede os dois, e so o ultimo pedido vale.
  useEffect(() => {
    const isCurrent = startRequest();
    const load = ownNucleo ? organizationApi.get().then((own) => [own]) : organizationApi.contacts();
    load
      .then((list) => {
        if (isCurrent()) setNucleos(list);
      })
      .catch(() => undefined);
  }, [ownNucleo, startRequest]);

  return (
    <div className="legal">
      <div className="legal__inner">
        <Link className="legal__back" to={user ? '/' : '/entrar'}>
          ← {user ? 'Voltar para a plataforma' : 'Voltar para o login'}
        </Link>
        <PrivacyContent nucleos={nucleos} />
      </div>
    </div>
  );
}

function PrivacyContent({ nucleos }: { nucleos: OrganizationContact[] }) {
  return (
    <article className="legal__text">
      <h1>Política de privacidade e termos de uso</h1>
      <p className="legal__version">Versão de {PRIVACY_VERSION_LABEL}</p>

      <h2>1. Quem cuida dos dados</h2>
      <p>
        Os núcleos do Engenheiros Sem Fronteiras (ESF) usam esta plataforma para organizar seus projetos, o trabalho
        voluntário e a prestação de contas. Cada núcleo é o responsável (controlador) pelos dados pessoais que trata
        aqui, nos termos da Lei Geral de Proteção de Dados (Lei 13.709/2018), e um núcleo não vê os dados do outro.
      </p>
      {nucleos.length > 0 ? (
        <ul>
          {nucleos.map((nucleo) => (
            <li key={nucleo.name}>
              <strong>{nucleo.name}</strong>
              {nucleo.legalName && nucleo.legalName !== nucleo.name ? `, ${nucleo.legalName}` : ''}
              {nucleo.cnpj ? `, CNPJ ${nucleo.cnpj}` : ''}:{' '}
              {nucleo.email ? <a href={`mailto:${nucleo.email}`}>{nucleo.email}</a> : 'fale com a coordenação do núcleo'}
            </li>
          ))}
        </ul>
      ) : null}

      <h2>2. Quais dados guardamos</h2>
      <ul>
        <li>
          <strong>De quem tem acesso:</strong> nome, e-mail, perfil de acesso, a data em que aceitou estes termos, o
          registro das alterações que fez na plataforma e, para quem entra com o Google, o número que identifica a conta.
        </li>
        <li>
          <strong>De voluntários:</strong> nome, e-mail, telefone, setor, habilidades, dia e mês do aniversário, foto,
          bairro e cidade onde mora (nunca o endereço), como se desloca, turnos em que costuma estar livre, observações
          da coordenação, participação em projetos e tarefas, horas e o termo de adesão assinado. No termo assinado pela
          tela ficam também o CPF, a data, o endereço de internet (IP) e o navegador usados, como prova da assinatura.
        </li>
        <li>
          <strong>De quem se inscreve para ser voluntário:</strong> nome, e-mail, WhatsApp, Instagram, bairro e cidade,
          turnos livres, formação, as respostas do formulário e o andamento da inscrição. A inscrição é só para maiores
          de 18 anos.
        </li>
        <li>
          <strong>Dos projetos:</strong> endereço e localização das obras, relatos de andamento, fotos e documentos —
          que podem mostrar beneficiários — e as autorizações de uso de imagem assinadas.
        </li>
      </ul>
      <p>
        A plataforma não pede dados sensíveis (como saúde, religião, origem racial ou opinião política), e o CPF só é
        pedido na assinatura do termo. Não registre nenhum deles nos campos livres.
      </p>

      <h2>3. Para que usamos</h2>
      <ul>
        <li>Planejar e acompanhar os projetos, distribuir tarefas e avisar cada pessoa do que é dela.</li>
        <li>Selecionar novos voluntários e conversar com quem se inscreveu.</li>
        <li>Organizar o voluntariado, incluindo o termo de adesão e os certificados de participação.</li>
        <li>Combinar as visitas às obras com quem está livre no turno e mora mais perto.</li>
        <li>Prestar contas a parceiros e financiadores, por meio de relatórios.</li>
        <li>Cumprir obrigações legais e proteger a organização em caso de questionamentos.</li>
      </ul>
      <p>
        As bases legais são a execução do termo de voluntariado, o legítimo interesse da organização em gerir suas
        atividades, o cumprimento de obrigação legal e o consentimento: o de quem se inscreve, dado no envio do
        formulário, e o de quem aparece nas fotos (ou de seus responsáveis, no caso de crianças e adolescentes).
      </p>

      <h2>4. Quem vê o quê dentro da plataforma</h2>
      <ul>
        <li>
          <strong>Todas as pessoas do núcleo com acesso:</strong> nome, foto, e-mail, telefone, aniversário, setor,
          habilidades, projetos e horas dos voluntários, além dos projetos, tarefas, registros, fotos e documentos do
          núcleo.
        </li>
        <li>
          <strong>Só a coordenação e a própria pessoa:</strong> observações, bairro, deslocamento, turnos livres, as
          datas de entrada e saída do núcleo e o termo assinado.
        </li>
        <li>
          <strong>Só quem cuida do recrutamento e os administradores do núcleo:</strong> as inscrições de novos
          voluntários. Quem se inscreveu acompanha a etapa por um link próprio.
        </li>
        <li>
          <strong>Gestão nacional do ESF:</strong> números somados de cada núcleo e o nome e o e-mail dos
          administradores, para dar suporte.
        </li>
        <li>
          <strong>Qualquer pessoa, na página pública de um programa:</strong> projetos, resultados e parceiros, sem
          nenhum voluntário identificado. Só existe quando o núcleo a liga.
        </li>
      </ul>

      <h2>5. Com quem compartilhamos</h2>
      <p>
        Não vendemos nem cedemos dados pessoais. Relatórios de projeto, que podem incluir nomes da equipe e fotos com
        autorização de uso de imagem, são enviados a parceiros e financiadores. Os serviços de hospedagem que mantêm a
        plataforma no ar tratam os dados apenas em nome da organização. Para achar um endereço ou um bairro no mapa, só
        o texto procurado é enviado ao OpenStreetMap, sem o nome de ninguém. As imagens do mapa também vêm de lá, então
        esse serviço recebe o endereço de internet (IP) de quem abre um mapa e a região vista.
      </p>
      <p>
        Quando a tela de entrada mostra o botão do Google, ele é carregado de lá: o Google recebe o endereço de internet
        (IP) de quem abre a tela e, se a pessoa entrar por ele, sabe que ela usou a plataforma. Do Google recebemos o nome,
        o e-mail, a foto e o número da conta, e guardamos só o número. Nada do que está na plataforma é enviado a ele por
        esse botão, e quem preferir entra com e-mail e senha.
      </p>
      <p>
        O núcleo pode ligar a plataforma ao seu Google Drive. Quando liga, uma cópia das fotos, dos documentos e dos
        relatórios dos projetos vai para a pasta dele, visível para quem o núcleo der acesso lá. Termos de adesão e
        autorizações de uso de imagem nunca vão para o Drive. Excluir um projeto na plataforma não apaga a cópia: quem
        apaga é o núcleo, no próprio Drive.
      </p>
      <p>
        Quem decide conectar uma IA (como o Claude ou o ChatGPT) à própria conta, em Conectar uma IA, escolhe enviar ao
        serviço dessa IA o que pedir a ela: projetos, tarefas, registros, horas e os próprios avisos, com os nomes de quem
        participa e, dos voluntários ativos, o setor e a quantidade de tarefas. Contatos, documentos e outros dados
        pessoais de voluntários não são enviados. O administrador do núcleo também pode ligar uma IA ao assistente do
        núcleo, uma conta que trabalha sozinha com as tarefas e recebe esses mesmos dados, menos os avisos de alguém; o que
        ela escreve aparece com "(IA)" ao lado do nome. A conexão pode ser desfeita a qualquer
        momento, revogando a chave.
      </p>

      <h2>6. Por quanto tempo</h2>
      <ul>
        <li>
          <strong>Voluntários:</strong> enquanto houver vínculo com o núcleo e pelo tempo necessário para a prestação de
          contas e a defesa de direitos. Depois, ou quando a pessoa pede, o núcleo pode anonimizar o cadastro: contato,
          foto, observações, disponibilidade, inscrição e acesso são apagados, e o histórico dos projetos continua, sem
          identificar quem era. Os documentos assinados ficam guardados, como prova, e o nome que alguém tenha escrito
          num texto é retirado a pedido.
        </li>
        <li>
          <strong>Quem se inscreveu e não entrou:</strong> os dados pessoais são apagados sozinhos 12 meses depois da
          última etapa da inscrição.
        </li>
        <li>
          <strong>Avisos da plataforma:</strong> até 60 dias.
        </li>
        <li>
          <strong>Cópias de segurança:</strong> o que é apagado ainda fica até 14 dias nas cópias de segurança, que só
          servem para recuperar a plataforma depois de uma falha.
        </li>
      </ul>

      <h2>7. Como protegemos</h2>
      <p>
        O acesso é feito com login individual, as senhas são guardadas de forma irreversível e um acesso desativado para
        de funcionar na hora. As alterações ficam registradas e os documentos assinados só abrem com login, para a
        coordenação e para quem assinou o termo. As fotos, inclusive a do cadastro, e os arquivos dos projetos abrem sem
        login para quem tiver o endereço exato deles: não o repasse a quem não precisa.
      </p>

      <h2>8. Seus direitos</h2>
      <p>
        Você pode pedir a confirmação e o acesso aos seus dados, a correção do que estiver errado, a anonimização ou a
        exclusão do que não for mais necessário, informações sobre o compartilhamento, e retirar o consentimento da
        inscrição ou do uso de imagem. Faça o pedido ao seu núcleo, no contato do começo desta página.
      </p>

      <h2>9. Termos de uso</h2>
      <ul>
        <li>O acesso é pessoal e intransferível; não compartilhe sua senha.</li>
        <li>Use as informações da plataforma apenas para as atividades da organização.</li>
        <li>
          Não baixe nem repasse dados pessoais além do necessário, e publique fotos de pessoas somente com autorização
          de uso de imagem.
        </li>
        <li>Quem publica um relato, arquivo ou foto é responsável pelo que publicou.</li>
        <li>
          Quem conecta uma IA responde pelo que ela fizer com a sua chave; a chave é pessoal, como a senha.
        </li>
        <li>A organização pode suspender acessos usados em desacordo com estes termos.</li>
      </ul>

      <h2>10. Mudanças</h2>
      <p>
        Esta política pode ser atualizada. Quando isso acontecer, a plataforma pedirá um novo aceite no próximo acesso.
      </p>
    </article>
  );
}
