FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 5000

RUN apt-get update && \
    apt-get install -y curl && \
    rm -rf /var/lib/apt/lists/*

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["MABLoadBalancer.Workers.csproj", "MABLoadBalancer.Workers/"]
RUN dotnet restore "MABLoadBalancer.Workers/MABLoadBalancer.Workers.csproj"
COPY . MABLoadBalancer.Workers/
WORKDIR "/src/MABLoadBalancer.Workers"
RUN dotnet build "MABLoadBalancer.Workers.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "MABLoadBalancer.Workers.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

ENV ASPNETCORE_URLS=http://0.0.0.0:5000

ENTRYPOINT ["dotnet", "MABLoadBalancer.Workers.dll"]