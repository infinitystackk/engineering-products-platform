FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["services/api/EngineeringProducts.Api/EngineeringProducts.Api.csproj", "services/api/EngineeringProducts.Api/"]
RUN dotnet restore "services/api/EngineeringProducts.Api/EngineeringProducts.Api.csproj"
COPY services/api/EngineeringProducts.Api/ services/api/EngineeringProducts.Api/
COPY infrastructure/terraform/multi-cloud/ /opt/terraform-iac/
WORKDIR /src/services/api/EngineeringProducts.Api
RUN dotnet publish "EngineeringProducts.Api.csproj" -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
ENV IaC__SourceRoot=/opt/terraform-iac
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /var/lib/engineering-products/artifacts \
    && chown -R $APP_UID:$APP_UID /var/lib/engineering-products/artifacts
EXPOSE 8080
USER $APP_UID
COPY --from=build /app/publish .
COPY --from=build --chown=$APP_UID:$APP_UID /opt/terraform-iac /opt/terraform-iac
ENTRYPOINT ["dotnet", "EngineeringProducts.Api.dll"]
