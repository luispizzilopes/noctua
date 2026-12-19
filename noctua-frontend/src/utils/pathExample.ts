export type OperatingSystem = 'windows' | 'macos' | 'linux';

// Exemplo de caminho no formato do sistema da instância (não do navegador: a instância pode estar em outra máquina).
const EXAMPLES: Record<OperatingSystem, string> = {
  windows: 'C:\\Users\\voce\\projetos\\app',
  macos: '/Users/voce/projetos/app',
  linux: '/home/voce/projetos/app',
};

// Enquanto o estado da instância não chegou (ou veio sem o sistema), um exemplo neutro que vale em qualquer um.
const NEUTRAL = 'Caminho completo da pasta';

export function pathExample(os: string | null | undefined): string {
  return os && os in EXAMPLES ? EXAMPLES[os as OperatingSystem] : NEUTRAL;
}

// Como a pessoa escolhe a pasta: o nome do gerenciador de arquivos do sistema.
export function fileManagerName(os: string | null | undefined): string {
  if (os === 'windows') return 'Explorer';
  if (os === 'macos') return 'Finder';
  return 'gerenciador de arquivos';
}
