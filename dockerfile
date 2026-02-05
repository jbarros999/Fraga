# -------- BUILD --------
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY FinanceProcessor.sln .
COPY FinanceProcessor.Worker/FinanceProcessor.Worker.csproj FinanceProcessor.Worker/

RUN dotnet restore

COPY . .
WORKDIR /src/FinanceProcessor.Worker
RUN dotnet publish -c Release -o /app/publish

# -------- RUNTIME --------
FROM mcr.microsoft.com/dotnet/runtime:8.0
WORKDIR /app

COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "FinanceProcessor.Worker.dll"]
