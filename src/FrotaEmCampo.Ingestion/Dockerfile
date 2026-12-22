FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["src/FrotaEmCampo.Ingestion/FrotaEmCampo.Ingestion.csproj", "src/FrotaEmCampo.Ingestion/"]
COPY ["src/FrotaEmCampo.Domain/FrotaEmCampo.Domain.csproj", "src/FrotaEmCampo.Domain/"]
COPY ["src/FrotaEmCampo.Infrastructure/FrotaEmCampo.Infrastructure.csproj", "src/FrotaEmCampo.Infrastructure/"]
RUN dotnet restore "src/FrotaEmCampo.Ingestion/FrotaEmCampo.Ingestion.csproj"

COPY src/FrotaEmCampo.Ingestion/ src/FrotaEmCampo.Ingestion/
COPY src/FrotaEmCampo.Domain/ src/FrotaEmCampo.Domain/
COPY src/FrotaEmCampo.Infrastructure/ src/FrotaEmCampo.Infrastructure/

RUN dotnet publish "src/FrotaEmCampo.Ingestion/FrotaEmCampo.Ingestion.csproj" -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS final
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "FrotaEmCampo.Ingestion.dll"]
