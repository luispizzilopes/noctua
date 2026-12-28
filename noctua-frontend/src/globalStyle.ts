import { createGlobalStyle } from 'styled-components';

const GlobalStyle = createGlobalStyle`
  @import url('https://fonts.googleapis.com/css2?family=Instrument+Sans:wght@400;500;600&family=JetBrains+Mono:wght@400;500&display=swap');

  /* Grafite neutro; o âmbar dos olhos da coruja é o único acento. Hairlines são o texto a 8%. */
  :root {
    color-scheme: dark;
    --sidebar: #0f0f10;
    --bg: #141415;
    --bg2: #0f0f10;
    --panel: #19191b;
    --panel2: #232325;
    --line: rgba(237, 237, 237, 0.08);
    --line-strong: rgba(237, 237, 237, 0.16);
    --text: #ededed;
    --muted: #a1a1a6;
    --dim: #85858b;
    --accent: #e0b45c;
    --accent2: #ecc989;
    --accent-bg: rgba(224, 180, 92, 0.1);
    --on-accent: #1a1405;
    --ok: #4cc38a;
    --ok-bg: rgba(76, 195, 138, 0.1);
    --err: #e5484d;
    --err-bg: rgba(229, 72, 77, 0.1);
    --warn: #d9a441;
    --warn-bg: rgba(217, 164, 65, 0.1);
    --info: #a1a1a6;
    --info-bg: rgba(237, 237, 237, 0.06);
    --violet: #a1a1a6;
    --violet-bg: rgba(237, 237, 237, 0.06);
    --highlight: inset 0 1px 0 rgba(255, 255, 255, 0.08);
    --radius: 14px;
    --radius-sm: 8px;
    --shadow: 0 12px 32px rgba(0, 0, 0, 0.45);
    --font-mono: 'JetBrains Mono', ui-monospace, monospace;
    --ease: cubic-bezier(0.22, 1, 0.36, 1);
    --fast: 140ms;
    --enter: 320ms;
  }

  [data-theme='light'] {
    color-scheme: light;
    --sidebar: #f4f4f5;
    --bg: #fafafa;
    --bg2: #f4f4f5;
    --panel: #ffffff;
    --panel2: #f4f4f5;
    --line: rgba(23, 23, 23, 0.08);
    --line-strong: rgba(23, 23, 23, 0.16);
    --text: #171717;
    --muted: #525252;
    --dim: #737373;
    --accent: #a8731a;
    --accent2: #8a5c0e;
    --accent-bg: rgba(168, 115, 26, 0.1);
    --on-accent: #ffffff;
    --ok: #16a34a;
    --err: #dc2626;
    --warn: #a8731a;
    --info: #525252;
    --violet: #525252;
    --info-bg: rgba(23, 23, 23, 0.05);
    --violet-bg: rgba(23, 23, 23, 0.05);
    /* Sem brilho no claro: o realce branco do tema escuro aparecia como uma linha branca no topo dos botões. */
    --highlight: 0 0 0 0 transparent;
    --shadow: 0 8px 24px rgba(0, 0, 0, 0.08);
  }

  * { box-sizing: border-box; }

  html, body, #root { margin: 0; height: 100%; }

  body {
    background: var(--bg);
    color: var(--text);
    font: 400 14px/20px 'Instrument Sans', system-ui, sans-serif;
    font-variant-numeric: tabular-nums;
    -webkit-font-smoothing: antialiased;
    text-rendering: optimizeLegibility;
  }

  h1, h2, h3, h4 { font-weight: 500; }
  strong, b { font-weight: 500; }
  p { margin: 0 0 12px; }

  button { font: inherit; color: inherit; cursor: pointer; }
  button:disabled { cursor: not-allowed; }
  input, select, textarea { font: inherit; color: var(--text); }
  code, .mono { font-family: var(--font-mono); font-size: 12.5px; }
  a { color: var(--accent2); text-decoration-color: var(--line-strong); text-underline-offset: 3px; }
  a:hover { text-decoration-color: currentColor; }

  :focus-visible {
    outline: 2px solid var(--accent);
    outline-offset: 2px;
    border-radius: 6px;
  }

  ::selection { background: var(--accent-bg); }

  * { scrollbar-width: thin; scrollbar-color: var(--line-strong) transparent; }

  /* Abaixo de 16px o Safari do iPhone amplia a página ao focar um campo. */
  @media (pointer: coarse) {
    input, select, textarea { font-size: 16px !important; }
  }

  /* Endereços e caminhos longos quebram em vez de empurrar a tela do telefone para o lado. */
  @media (max-width: 640px) {
    code, .mono { overflow-wrap: anywhere; }
  }

  @media (prefers-reduced-motion: reduce) {
    *, *::before, *::after { animation-duration: 1ms !important; transition-duration: 1ms !important; }
  }
`;

export default GlobalStyle;
