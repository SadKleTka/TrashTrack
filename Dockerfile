# Образ сайта TrashTrack для Render. БД — внешняя (Neon), секреты — переменные окружения сервиса:
# ConnectionStrings__DefaultConnection, TwoGis__ApiKey, Jwt__Key, Auth__EmployeeCode

# --- Сборка ---
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Сначала только проекты и источники пакетов: restore кэшируется, пока не поменялись зависимости
COPY nuget.config ./
COPY nuget-local/ nuget-local/
COPY Enum/Enums/Enums.csproj Enum/Enums/
COPY DomainModel/Models/Models.csproj DomainModel/Models/
COPY DataManager/DataContract/DataContract.csproj DataManager/DataContract/
COPY Security/Authentication/Authentication.csproj Security/Authentication/
COPY Manager/ServiceManager/ServiceManager.csproj Manager/ServiceManager/
COPY Service/Common/Common.csproj Service/Common/
COPY TrashTrack.Mvc/TrashTrack.Mvc.csproj TrashTrack.Mvc/
RUN dotnet restore TrashTrack.Mvc/TrashTrack.Mvc.csproj

COPY . .
RUN dotnet publish TrashTrack.Mvc/TrashTrack.Mvc.csproj -c Release -o /app --no-restore -p:UseAppHost=false

# --- Запуск ---
# Обычный (Debian) образ, а не alpine/chiseled: в нём есть ICU для русских дат в графике вывоза и сертификаты для SSL к Neon
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .

ENV ASPNETCORE_ENVIRONMENT=Production
USER $APP_UID
EXPOSE 10000

# Render сообщает порт в переменной PORT (по умолчанию 10000) — сайт слушает его
ENTRYPOINT ["sh", "-c", "ASPNETCORE_HTTP_PORTS=${PORT:-10000} exec dotnet TrashTrack.Mvc.dll"]
