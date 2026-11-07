FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["EngineeringProducts.Api.csproj", "./"]
RUN dotnet restore "EngineeringProducts.Api.csproj"
COPY . .
RUN dotnet restore "EngineeringProducts.Api.csproj"
RUN dotnet publish "EngineeringProducts.Api.csproj" -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /var/lib/engineering-products/artifacts \
    && chown -R $APP_UID:$APP_UID /var/lib/engineering-products/artifacts
EXPOSE 8080
USER $APP_UID
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "EngineeringProducts.Api.dll"]
