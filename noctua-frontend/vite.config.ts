import react from '@vitejs/plugin-react';
import { defineConfig, loadEnv } from 'vite';

// O backend só aceita Host 127.0.0.1/localhost na porta da instância (RN-P09);
// por isso o proxy reescreve o Host (changeOrigin).
// A URL do backend vem de NOCTUA_BACKEND_URL (.env); só vale no servidor de desenvolvimento.
export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), '');
  const backend = env.NOCTUA_BACKEND_URL || 'http://127.0.0.1:15000';

  return {
    plugins: [react()],
    server: {
      proxy: {
        '/api': { target: backend, changeOrigin: true },
        '/hubs': { target: backend, changeOrigin: true, ws: true },
      },
    },
  };
});
