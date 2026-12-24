# Образ API. Збирати з кореня репозиторію:
#   docker build -f src/Api/Dockerfile -t toolsnap-api .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Спершу лише файли проєктів: шар із пакетами NuGet кешується, поки вони не змінились.
COPY src/Domain/Domain.csproj src/Domain/
COPY src/Application/Application.csproj src/Application/
COPY src/Infrastructure/Infrastructure.csproj src/Infrastructure/
COPY src/Detection/ToolSnap.Detection.csproj src/Detection/
COPY src/Api/Api.csproj src/Api/
# Лише архітектура образу: інакше рідні бібліотеки всіх систем додають 650 МБ.
ARG TARGETARCH
RUN dotnet restore src/Api/Api.csproj -a $TARGETARCH
COPY src/ src/
RUN dotnet publish src/Api/Api.csproj -c Release -o /app -a $TARGETARCH --no-restore
# Тека спільного тому фото: власник — непривілейований користувач app образу.
RUN mkdir -p /data/uploads

# chiseled-extra: лише .NET, ICU (сортування українською) і часові пояси, без оболонки й менеджера пакетів —
# образ менший, і атакувати в ньому майже нічого. Уже працює від непривілейованого користувача.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra
WORKDIR /app
COPY --from=build --chown=$APP_UID:$APP_UID /data /data
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://0.0.0.0:8080 \
    FileStorage__Root=/data/uploads
EXPOSE 8080
ENTRYPOINT ["dotnet", "Api.dll"]
