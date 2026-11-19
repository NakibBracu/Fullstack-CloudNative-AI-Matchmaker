# ==========================================
# STAGE 1: Build 
# ==========================================
FROM node:24-alpine AS build
WORKDIR /app

# Copy package files and install dependencies cleanly
COPY package.json package-lock.json ./
RUN npm ci

# Copy the rest of the Angular code and build it
COPY . .
RUN npm run build -- --configuration=production

# ==========================================
# STAGE 2: Serve (Nginx)
# ==========================================
FROM nginx:1.31.9-alpine
WORKDIR /usr/share/nginx/html

# Remove default Nginx static assets
RUN rm -rf ./*

# Copy the compiled files from the modern Angular application builder
COPY --from=build /app/dist/client/browser .

# Copy our custom Nginx routing and security configuration
COPY nginx.conf /etc/nginx/conf.d/default.conf

EXPOSE 80
CMD ["nginx", "-g", "daemon off;"]