FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY services/api/EngineeringProducts.Api/EngineeringProducts.Api.csproj services/api/EngineeringProducts.Api/
COPY services/dataops/EngineeringProducts.DataOps.Worker/EngineeringProducts.DataOps.Worker.csproj services/dataops/EngineeringProducts.DataOps.Worker/
RUN dotnet restore services/dataops/EngineeringProducts.DataOps.Worker/EngineeringProducts.DataOps.Worker.csproj
COPY services/api/ services/api/
COPY services/dataops/ services/dataops/
RUN dotnet publish services/dataops/EngineeringProducts.DataOps.Worker/EngineeringProducts.DataOps.Worker.csproj -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /out/ ./
RUN chown -R 10001:10001 /app
USER 10001:10001
ENV DOTNET_EnableDiagnostics=0
ENTRYPOINT ["dotnet", "EngineeringProducts.DataOps.Worker.dll"]
