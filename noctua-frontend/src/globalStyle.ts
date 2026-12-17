import { createGlobalStyle } from 'styled-components';

const GlobalStyle = createGlobalStyle`
  @import url('https://fonts.googleapis.com/css2?family=Inter:wght@400;500;600;700&family=JetBrains+Mono:wght@400;500&display=swap');

  :root {
    color-scheme: dark;
    --bg: #0d1017;
    --bg2: #131722;
    --panel: #171c29;
    --panel2: #1d2333;
    --line: #262d40;
    --text: #e6e9f2;
    --muted: #8b93a8;
    --dim: #5d667c;
    --accent: #e0b45c;
    --accent2: #f3cf86;
    --accent-bg: rgba(224, 180, 92, 0.12);
    --on-accent: #1a1405;
    --ok: #4fc38a;
    --ok-bg: rgba(79, 195, 138, 0.12);
    --err: #ef6b6b;
    --err-bg: rgba(239, 107, 107, 0.12);
    --warn: #f0a44b;
    --warn-bg: rgba(240, 164, 75, 0.12);
    --info: #6aa8ff;
    --info-bg: rgba(106, 168, 255, 0.12);
    --violet: #a98bff;
    --violet-bg: rgba(169, 139, 255, 0.12);
    --radius: 10px;
    --radius-sm: 8px;
    --shadow: 0 8px 30px rgba(0, 0, 0, 0.35);
    --font-mono: 'JetBrains Mono', ui-monospace, monospace;
  }

  [data-theme='light'] {
    color-scheme: light;
    --bg: #f5f6f9;
    --bg2: #eef0f5;
    --panel: #ffffff;
    --panel2: #f6f7fb;
    --line: #e2e5ee;
    --text: #1b2030;
    --muted: #5f6880;
    --dim: #9aa1b4;
    --accent: #b07d1e;
    --accent2: #8f6312;
    --accent-bg: rgba(176, 125, 30, 0.1);
    --on-accent: #ffffff;
    --shadow: 0 8px 30px rgba(20, 30, 60, 0.12);
  }

  * { box-sizing: border-box; }

  html, body, #root { margin: 0; height: 100%; }

  body {
    background: var(--bg);
    color: var(--text);
    font: 14px/1.5 Inter, system-ui, sans-serif;
    -webkit-font-smoothing: antialiased;
  }

  button { font: inherit; color: inherit; cursor: pointer; }
  button:disabled { cursor: not-allowed; }
  input, select, textarea { font: inherit; color: var(--text); }
  code, .mono { font-family: var(--font-mono); font-size: 12.5px; }
  a { color: var(--accent2); }
`;

export default GlobalStyle;
