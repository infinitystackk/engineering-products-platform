FROM hashicorp/terraform:1.8.5 AS terraform

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY services/infrastructure/EngineeringProducts.Infrastructure.Worker/EngineeringProducts.Infrastructure.Worker.csproj ./
RUN dotnet restore EngineeringProducts.Infrastructure.Worker.csproj
COPY services/infrastructure/EngineeringProducts.Infrastructure.Worker/ ./
RUN dotnet publish EngineeringProducts.Infrastructure.Worker.csproj -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /out/ ./
COPY --from=terraform /bin/terraform /usr/local/bin/terraform
RUN useradd --uid 10001 --no-create-home --shell /usr/sbin/nologin worker && mkdir -p /work && chown 10001:10001 /work
USER 10001:10001
ENV DOTNET_EnableDiagnostics=0
ENTRYPOINT ["dotnet", "EngineeringProducts.Infrastructure.Worker.dll"]
