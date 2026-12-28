/**
 * Globo do logotipo da ESF: menu lateral, login, primeiro acesso e pagina publica sem logo do nucleo. Vai num
 * quadrado branco, com um fio em volta no menu lateral. A imagem (public/icons/globe.png) e o globo do icone instalado, sem o fundo branco. Decorativo: o nome vem
 * sempre ao lado.
 */
export function BrandMark() {
  return (
    <span className="sidebar__mark">
      <img src="/icons/globe.png" alt="" width={22} height={22} />
    </span>
  );
}
