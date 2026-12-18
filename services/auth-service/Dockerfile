FROM node:24-bookworm-slim AS build

WORKDIR /app

COPY package.json package-lock.json ./
COPY services/auth-service/package.json services/auth-service/package.json
RUN npm ci --no-audit --no-fund
COPY contracts contracts
COPY services/auth-service services/auth-service
RUN npm run build
RUN npm prune --omit=dev --no-audit --no-fund
FROM node:24-bookworm-slim
WORKDIR /app
COPY --from=build /app/node_modules node_modules
COPY --from=build /app/services/auth-service/dist dist
COPY --from=build /app/contracts contracts
USER node
CMD ["node", "dist/services/auth-service/src/main.js"]
