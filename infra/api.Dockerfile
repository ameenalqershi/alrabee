FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source/backend
COPY backend/ ./
RUN dotnet restore src/AlRabee.Api/AlRabee.Api.csproj
RUN dotnet publish src/AlRabee.Api/AlRabee.Api.csproj --no-restore -c Release -o /out /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
USER root
RUN install -d -m 0700 -o app -g app /var/lib/alrabee/storage
COPY --from=build /out/ ./
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "AlRabee.Api.dll"]
