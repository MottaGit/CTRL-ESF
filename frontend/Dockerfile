# ---------- build ----------
FROM node:24-alpine AS build
WORKDIR /app
COPY package.json package-lock.json* ./
RUN npm ci
COPY . .
RUN npm run build

# ---------- runtime ----------
FROM nginx:alpine AS final
# O nginx troca ${API_UPSTREAM} e ${API_HOST_HEADER} ao iniciar (so as variaveis definidas; $host e os demais ficam).
# Padrao = docker compose. No Azure Container Apps: API_UPSTREAM=http://esf-api e API_HOST_HEADER=<fqdn interno da API>.
ENV API_UPSTREAM=http://api:8080 \
    API_HOST_HEADER='$host'
COPY nginx.conf.template /etc/nginx/templates/default.conf.template
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 80
