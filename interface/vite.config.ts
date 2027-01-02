import tailwindcss from "@tailwindcss/vite";
import react from "@vitejs/plugin-react";
import { defineConfig } from "vite";

export default defineConfig(({ command }) => ({
  // Le simulateur et le Dev Panel n'existent que sous « npm run dev » (et dans vitest) : à la construction, leur code disparaît.
  define: { __DEV_SIMULATOR__: JSON.stringify(command === "serve") },
  // Chemins relatifs : la page doit aussi s'ouvrir depuis un dossier local (Tauri, Electron, WebView2).
  base: "./",
  plugins: [react(), tailwindcss()],
  // Les alias « @/ » viennent de tsconfig.json.
  // La version légère de Lottie suffit et n'appelle jamais `eval`, que la page interdit.
  resolve: { tsconfigPaths: true, alias: [{ find: /^lottie-web(\/build\/player\/lottie(\.js)?)?$/, replacement: "lottie-web/build/player/lottie_light.js" }] },
  // Licences des bibliothèques embarquées, jointes à l'exe avec la page (MIT et OFL le demandent).
  build: { license: { fileName: "licences.md" } },
  server: { port: 5178, strictPort: true, host: "127.0.0.1" },
  preview: { port: 5179, strictPort: true, host: "127.0.0.1" },
}));
