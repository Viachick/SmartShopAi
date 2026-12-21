ARG REGISTRY=mcr.microsoft
FROM ${REGISTRY}.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["SmartShopAi.csproj", "./"]
RUN dotnet restore "SmartShopAi.csproj"
COPY . .
RUN dotnet publish "SmartShopAi.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM https://microsoft.com AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "SmartShopAi.dll"]
