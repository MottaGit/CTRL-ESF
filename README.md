# CTRL ESF

Plataforma de gestão dos núcleos da **Engenheiros Sem Fronteiras (ESF)**. Reúne num só lugar os projetos sociais de
cada núcleo (andamento, tarefas, voluntários, indicadores, arquivos e relatórios) e dá à gestão nacional uma visão
consolidada de todos eles.

É uma aplicação web online, hospedada no **Microsoft Azure**. Basta um navegador, no computador ou no celular, e um
acesso liberado pelo núcleo.

## Principais funcionalidades

- **Início:** as tarefas, os projetos e os aniversariantes de quem está logado.
- **Projetos:** status, prazo, responsável, equipe, localização e mapa. Cada projeto tem registros de andamento (texto
  e fotos), tarefas, indicadores, horas lançadas e arquivos.
- **Programas:** agrupam projetos parecidos (ex.: banheiros, hortas comunitárias), com modelo de projeto, parceiros,
  metas e resultados somados.
- **Tarefas:** dos projetos e dos setores do núcleo, em lista ou quadro (kanban), com responsável, prazo, checklist,
  anexos, comentários com menção e visitas.
- **Voluntários:** cadastro por setor, situação e competências, histórico de entrada e saída, horas de voluntariado,
  termo de adesão assinado online e certificado em PDF.
- **Indicadores:** números de resultado de cada projeto, incluindo os indicadores nacionais, obrigatórios em todos.
- **Arquivos:** documentos e fotos de cada projeto e autorização de imagem dos beneficiários.
- **Relatórios em PDF:** por programa, período e projetos, em versão resumida ou completa.
- **Página pública do programa:** link só de leitura para parceiros e financiadores.
- **Gestão nacional:** painel com os números agregados de todos os núcleos, sem acesso a dados pessoais.
- **Planilhas:** exportação e importação de projetos e voluntários em Excel.
- **Google Drive:** cópia automática dos arquivos e registros para o Drive compartilhado do núcleo.
- **Conexão com IA:** Claude ou ChatGPT podem consultar e atualizar a plataforma, com as permissões de quem conectou.
- **Também:** busca geral, avisos, histórico de alterações, uso no celular, consulta sem internet e privacidade
  conforme a LGPD (aceite dos termos e anonimização de voluntários).

## Núcleos e perfis de acesso

Vários núcleos (Porto Alegre, Curitiba…) usam a mesma plataforma, e cada um só enxerga os próprios dados.

| Perfil | O que pode fazer |
| --- | --- |
| **Administrador** | tudo no núcleo, inclusive usuários, configurações e exclusão de projetos |
| **Coordenador** | criar e editar projetos, programas, voluntários e indicadores; dar acesso a voluntários |
| **Usuário** | consultar o núcleo; criar e atualizar tarefas, registros de andamento, indicadores e arquivos |
| **Gestão nacional** | área Nacional: núcleos, indicadores nacionais e painel consolidado |

## Tecnologia

- **Frontend:** React + TypeScript (Vite)
- **Backend:** ASP.NET Core 10 Web API + Entity Framework Core 10
- **Banco de dados:** PostgreSQL 16
- **Hospedagem:** Microsoft Azure

## Desenvolvimento

Requisitos: .NET SDK 10, Node.js 24+ e um PostgreSQL acessível.

```bash
cd backend/Esf.Api && dotnet run              # API em http://localhost:5080
cd frontend && npm install && npm run dev     # site em http://localhost:5173
cd backend && dotnet test                     # testes
```

Ao iniciar, a API aplica as migrações do banco. Com o banco vazio, cria dados de demonstração (desligue com
`Seed__Enabled=false` em produção). Arquitetura e convenções de código estão em [CLAUDE.md](CLAUDE.md).
