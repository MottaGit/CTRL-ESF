import { fold } from './labels';

/**
 * Nome do projeto sem o programa na frente, porque quem trabalha nele fala da pessoa ou do lugar: "Banheiro Direito da
 * Gente - Sra. Beatriz" vira "Sra. Beatriz" (o programa vai na linha de baixo). So corta quando o comeco e mesmo o
 * programa ("Reforma - Casa da Dona Lúcia", do programa "Reforma de moradias"). Sem traco, o nome fica inteiro e o
 * programa que ja aparece nele nao se repete ("Horta Comunitária do Cristal").
 */
export function shortProjectName(name: string, programName: string | null): { title: string; program: string | null } {
  if (!programName) return { title: name, program: null };
  const program = fold(programName);
  const [, before, after] = /^(.{3,}?)(?:\s+[-–—]|:)\s+(.+)$/.exec(name) ?? [];
  if (before && program.startsWith(fold(before))) return { title: after, program: programName };
  return { title: name, program: fold(name).startsWith(program) ? null : programName };
}
