# Stage 1: build
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copia a solução e projetos
COPY FinanceProcessor.sln .
COPY FinanceProcessor.Worker/FinanceProcessor.Worker.csproj FinanceProcessor.Worker/
COPY FinanceProcessor.Tests/FinanceProcessor.Tests.csproj FinanceProcessor.Tests/

# Restaura pacotes
RUN dotnet restore

# Copia todo o código
COPY . .

# Build + publish
RUN dotnet publish FinanceProcessor.Worker/FinanceProcessor.Worker.csproj -c Release -o /app/publish

# Stage 2: runtime
FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app

# Copia binário publicado
COPY --from=build /app/publish .

# Entrada da aplicação
ENTRYPOINT ["dotnet", "FinanceProcessor.Worker.dll"]

