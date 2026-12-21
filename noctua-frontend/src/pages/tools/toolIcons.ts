import {
  siApachemaven,
  siBun,
  siComposer,
  siCurl,
  siDeno,
  siDocker,
  siDotnet,
  siGit,
  siGithub,
  siGnu,
  siGo,
  siGradle,
  siNodedotjs,
  siNpm,
  siOpenjdk,
  siPandoc,
  siPhp,
  siPnpm,
  siPython,
  siPypi,
  siRuby,
  siRust,
  siUv,
  siYarn,
  type SimpleIcon,
} from 'simple-icons';

// Logos oficiais (simple-icons). Cargo usa o do Rust; o jq não tem logo ali e cai no ícone genérico.
const ICONS: Record<string, SimpleIcon> = {
  dotnet: siDotnet,
  node: siNodedotjs,
  python: siPython,
  java: siOpenjdk,
  go: siGo,
  rust: siRust,
  ruby: siRuby,
  php: siPhp,
  deno: siDeno,
  bun: siBun,
  npm: siNpm,
  pnpm: siPnpm,
  yarn: siYarn,
  pip: siPypi,
  uv: siUv,
  cargo: siRust,
  composer: siComposer,
  maven: siApachemaven,
  gradle: siGradle,
  git: siGit,
  gh: siGithub,
  docker: siDocker,
  make: siGnu,
  curl: siCurl,
  pandoc: siPandoc,
};

export interface ToolBrand {
  path: string;
  // Cor da marca; nulo quando é escura ou clara demais para funcionar nos dois temas (usa a cor do texto).
  color: string | null;
}

export function toBrand(icon: SimpleIcon): ToolBrand {
  const light = luminance(icon.hex);
  return { path: icon.path, color: light < 0.12 || light > 0.85 ? null : `#${icon.hex}` };
}

function luminance(hex: string) {
  const [r, g, b] = [0, 2, 4].map((i) => parseInt(hex.slice(i, i + 2), 16) / 255);
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

export function getToolBrand(id: string): ToolBrand | null {
  const icon = ICONS[id];
  return icon ? toBrand(icon) : null;
}
