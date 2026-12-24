FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY Directory.Build.props global.json Schoolly.sln ./
COPY src/ src/
RUN dotnet publish src/Api/Schoolly.Api.csproj -c Release -o /app/publish --no-self-contained

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
# Run as non-root user per MASTER-PROMPT.md security requirements
USER $APP_UID
COPY --from=build /app/publish .
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "Schoolly.Api.dll"]
