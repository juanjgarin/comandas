# Frontend: multi-stage build, same idea as the .NET services. Build context = this folder:
#   docker build -t comandas/web:dev src/Web/comandas-web
#
# Stage 1 (build) has Node and the dependencies; stage 2 (final) has only nginx and the static files.
# Node, node_modules and the sources never reach the image that runs.

# ---------- Stage 1: install and build ----------
FROM node:22-alpine AS build
WORKDIR /app

# Dependencies first: this layer is cached until package.json or the lock file change.
COPY package.json package-lock.json ./
RUN npm ci

COPY . .
RUN npm run build

# ---------- Stage 2: nginx serves the bundle and forwards the API ----------
# The "unprivileged" image runs as a non-root user and listens on 8080 (same rule as the .NET images, D8).
FROM nginxinc/nginx-unprivileged:1.29-alpine AS final

# Templates in this folder are filled with the container's environment variables at start-up (GATEWAY_URL).
COPY nginx.conf.template /etc/nginx/templates/default.conf.template
COPY --from=build /app/dist /usr/share/nginx/html

ENV GATEWAY_URL=http://gateway:8080
EXPOSE 8080
