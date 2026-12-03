FROM node:22-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
ARG VITE_PARKING_PROJECT_CODE=
ENV VITE_PARKING_PROJECT_CODE=$VITE_PARKING_PROJECT_CODE
RUN npm run build

FROM nginx:1.27-alpine AS runtime
RUN apk add --no-cache gettext
COPY nginx.conf.template /opt/nginx.conf.template
COPY --from=build /app/dist /usr/share/nginx/html
ENV ADMIN_API_KEY=
EXPOSE 80
CMD ["/bin/sh", "-c", "envsubst '${ADMIN_API_KEY}' < /opt/nginx.conf.template > /etc/nginx/conf.d/default.conf && nginx -g 'daemon off;'"]
