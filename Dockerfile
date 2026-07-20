# ---- Build stage ----
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy just the project files first so restore is cached across builds unless
# a .csproj actually changes - avoids re-restoring on every source edit.
COPY AiEngineeringSensor.sln .
COPY src/AiEngineeringSensor.Core/AiEngineeringSensor.Core.csproj src/AiEngineeringSensor.Core/
COPY src/AiEngineeringSensor.GitHub/AiEngineeringSensor.GitHub.csproj src/AiEngineeringSensor.GitHub/
COPY src/AiEngineeringSensor.Ai/AiEngineeringSensor.Ai.csproj src/AiEngineeringSensor.Ai/
COPY src/AiEngineeringSensor.Data/AiEngineeringSensor.Data.csproj src/AiEngineeringSensor.Data/
COPY src/AiEngineeringSensor.Api/AiEngineeringSensor.Api.csproj src/AiEngineeringSensor.Api/
COPY src/AiEngineeringSensor.ParserSandbox/AiEngineeringSensor.ParserSandbox.csproj src/AiEngineeringSensor.ParserSandbox/
COPY src/AiEngineeringSensor.DiagnosisSandbox/AiEngineeringSensor.DiagnosisSandbox.csproj src/AiEngineeringSensor.DiagnosisSandbox/
COPY src/AiEngineeringSensor.Tests/AiEngineeringSensor.Tests.csproj src/AiEngineeringSensor.Tests/

RUN dotnet restore src/AiEngineeringSensor.Api/AiEngineeringSensor.Api.csproj

# Now bring in the rest of the source and publish just the API - the sandbox
# tools and test project don't need to ship in the runtime image.
COPY . .
RUN dotnet publish src/AiEngineeringSensor.Api/AiEngineeringSensor.Api.csproj \
    -c Release -o /app --no-restore

# ---- Runtime stage ----
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app .

# The SQLite file gets written under /app by default (see appsettings.json's
# ConnectionStrings:Sensor). docker-compose.yml overrides that to /app/data
# and mounts a volume there so data survives container recreation.
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "AiEngineeringSensor.Api.dll"]
