FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["src/FrotaEmCampo.Api/FrotaEmCampo.Api.csproj", "src/FrotaEmCampo.Api/"]
COPY ["src/FrotaEmCampo.Domain/FrotaEmCampo.Domain.csproj", "src/FrotaEmCampo.Domain/"]
COPY ["src/FrotaEmCampo.Infrastructure/FrotaEmCampo.Infrastructure.csproj", "src/FrotaEmCampo.Infrastructure/"]
RUN dotnet restore "src/FrotaEmCampo.Api/FrotaEmCampo.Api.csproj"

COPY src/FrotaEmCampo.Api/ src/FrotaEmCampo.Api/
COPY src/FrotaEmCampo.Domain/ src/FrotaEmCampo.Domain/
COPY src/FrotaEmCampo.Infrastructure/ src/FrotaEmCampo.Infrastructure/

RUN dotnet publish "src/FrotaEmCampo.Api/FrotaEmCampo.Api.csproj" -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "FrotaEmCampo.Api.dll"]
