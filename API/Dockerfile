# ==========================================
# STAGE 1: Build (Heavy SDK)
# ==========================================
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy only the project file first to cache the NuGet restore layer
COPY ["API.csproj", "./"]
RUN dotnet restore "API.csproj"

# Copy the rest of your API code and publish it
COPY . .
RUN dotnet publish "API.csproj" -c Release -o /app/publish /p:UseAppHost=false

# ==========================================
# STAGE 2: Runtime (Lightweight)
# ==========================================
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Expose the standard internal Docker port for modern .NET apps
EXPOSE 8080

# Copy the compiled binaries from the Build stage
COPY --from=build /app/publish .

# Create the persistent data directory for SQLite/Hangfire
RUN mkdir -p /app/data

# Tell the container how to start your app
ENTRYPOINT ["dotnet", "API.dll"]