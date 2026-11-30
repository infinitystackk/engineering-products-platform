ARG ALPINE_VERSION=3.24
FROM node:22-alpine${ALPINE_VERSION} AS dependencies
WORKDIR /app
COPY apps/web/package.json apps/web/package-lock.json ./
RUN npm ci

FROM node:22-alpine${ALPINE_VERSION} AS build
WORKDIR /workspace/apps/web
ENV NEXT_TELEMETRY_DISABLED=1
COPY --from=dependencies /app/node_modules ./node_modules
COPY apps/web/ ./
COPY products/ai-data/engineering-ai-data/PRODUCT.json /workspace/products/ai-data/engineering-ai-data/PRODUCT.json
RUN npm run build

FROM alpine:${ALPINE_VERSION} AS runtime
WORKDIR /app
ENV NODE_ENV=production
ENV NEXT_TELEMETRY_DISABLED=1
ENV PORT=3000
ENV HOSTNAME=0.0.0.0
RUN apk add --no-cache ca-certificates libatomic libstdc++ \
    && addgroup --system --gid 1001 nodejs \
    && adduser --system --uid 1001 nextjs
COPY --from=build /usr/local/bin/node /usr/local/bin/node
RUN node --version && ! command -v npm && ! command -v yarn
COPY --from=build /workspace/apps/web/public ./public
COPY --from=build --chown=nextjs:nodejs /workspace/apps/web/.next/standalone ./
COPY --from=build --chown=nextjs:nodejs /workspace/apps/web/.next/static ./.next/static
USER nextjs
EXPOSE 3000
CMD ["node", "server.js"]
