FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/AiTasks.Core/AiTasks.Core.csproj src/AiTasks.Core/
COPY src/AiTasks.Host/AiTasks.Host.csproj src/AiTasks.Host/
RUN dotnet restore src/AiTasks.Host
COPY src src
RUN dotnet publish src/AiTasks.Host -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# The database lives in /data. Create it owned by the unprivileged user so a fresh volume is writable.
RUN mkdir /data && chown $APP_UID /data
ENV AITASKS_MODE=server AITASKS_DATA=/data
VOLUME /data
# 8081 is Claude's tools, served only when AITASKS_MCP_KEY is set (docs/deploy.md).
EXPOSE 8080 8081
USER $APP_UID
ENTRYPOINT ["dotnet", "AiTasks.Host.dll"]
