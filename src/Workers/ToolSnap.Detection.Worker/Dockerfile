# Образ сервісу розпізнавання. Збирати з кореня репозиторію:
#   docker build -f src/Workers/ToolSnap.Detection.Worker/Dockerfile -t toolsnap-detection .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/Domain/Domain.csproj src/Domain/
COPY src/Application/Application.csproj src/Application/
COPY src/Infrastructure/Infrastructure.csproj src/Infrastructure/
COPY src/Detection/ToolSnap.Detection.csproj src/Detection/
COPY src/Workers/ToolSnap.Workers.Common/ToolSnap.Workers.Common.csproj src/Workers/ToolSnap.Workers.Common/
COPY src/Workers/ToolSnap.Detection.Worker/ToolSnap.Detection.Worker.csproj src/Workers/ToolSnap.Detection.Worker/
RUN dotnet restore src/Workers/ToolSnap.Detection.Worker/ToolSnap.Detection.Worker.csproj
COPY src/ src/
RUN dotnet publish src/Workers/ToolSnap.Detection.Worker/ToolSnap.Detection.Worker.csproj \
    -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
# Npgsql пробує GSSAPI (Kerberos) при з'єднанні; без бібліотеки в журналі «Cannot load library libgssapi_krb5.so.2».
RUN apt-get update && apt-get install -y --no-install-recommends libgssapi-krb5-2 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .
# Порт лише для /health/live і /health/ready у внутрішній мережі compose.
# Urls перекриває значення з appsettings.json (127.0.0.1:5032 для локального запуску).
ENV ASPNETCORE_URLS=http://0.0.0.0:8080 \
    Urls=http://0.0.0.0:8080 \
    FileStorage__Root=/data/uploads
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "ToolSnap.Detection.Worker.dll"]
