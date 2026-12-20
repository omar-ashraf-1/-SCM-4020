FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ServiceB/ServiceB.csproj ServiceB/
COPY ServiceB/Protos/ ServiceB/Protos/
RUN dotnet restore ServiceB/ServiceB.csproj
COPY ServiceB/ ServiceB/
RUN dotnet publish ServiceB/ServiceB.csproj -c Release -o /app/publish --no-restore
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
ENV GRPC_PORT=5292
EXPOSE 5292
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "ServiceB.dll"]
