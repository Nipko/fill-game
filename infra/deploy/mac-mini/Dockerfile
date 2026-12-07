# Imagen del servidor propio de Tintalú (infra/server/): las mismas funciones de functions/ en un proceso Node 24.
# Contexto de construcción: infra/ (compose.yaml lo fija). Versiones fijadas por etiqueta exacta y digest.
FROM node:24.23.0-alpine@sha256:c20202e30389495313c0525dea9595a486ff2b09dda6bdf40bf95706e2498a54 AS build
WORKDIR /src
COPY package.json package-lock.json ./
# Sin scripts de instalación: solo hace falta esbuild (ya en el lockfile) para empaquetar.
RUN npm ci --ignore-scripts --no-audit --no-fund
COPY tsconfig.json ./
COPY contracts ./contracts
COPY functions ./functions
COPY server ./server
RUN npx esbuild server/main.ts server/ddb-copy.ts --bundle --platform=node --format=esm --target=node24 \
      --sourcemap --outdir=dist --out-extension:.js=.mjs \
      --banner:js="import { createRequire } from 'module';const require = createRequire(import.meta.url);"

FROM node:24.23.0-alpine@sha256:c20202e30389495313c0525dea9595a486ff2b09dda6bdf40bf95706e2498a54
ENV NODE_ENV=production NODE_OPTIONS=--enable-source-maps PORT=8080
WORKDIR /app
COPY --from=build /src/dist/ ./
USER node
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --retries=3 CMD wget -qO- http://127.0.0.1:8080/healthz >/dev/null || exit 1
CMD ["node", "main.mjs"]
