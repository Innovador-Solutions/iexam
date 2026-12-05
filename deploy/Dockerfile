# Builds one .NET host (Api / ExamApi / Worker / Migrator). Build context = repo root.
#   docker build -f deploy/Dockerfile \
#     --build-arg PROJECT=Hosts/iExam.Hosts.Api/iExam.Hosts.Api.csproj \
#     --build-arg ASSEMBLY=iExam.Hosts.Api.dll -t iexam-api .
# syntax=docker/dockerfile:1

ARG DOTNET_VERSION=10.0

FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS build
ARG PROJECT=Hosts/iExam.Hosts.Api/iExam.Hosts.Api.csproj
WORKDIR /src
COPY src/backend/ ./
RUN dotnet restore iExam.slnx
RUN dotnet publish "${PROJECT}" -c Release -o /app --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION} AS final
ARG ASSEMBLY=iExam.Hosts.Api.dll
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    APP_DLL=${ASSEMBLY}
EXPOSE 8080
# Run as the non-root user shipped in the .NET images.
USER $APP_UID
ENTRYPOINT ["sh", "-c", "exec dotnet \"$APP_DLL\""]
