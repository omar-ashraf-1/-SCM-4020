FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ServiceA/ServiceA.csproj ServiceA/
COPY ServiceB/Protos/capacity.proto ServiceB/Protos/
RUN dotnet restore ServiceA/ServiceA.csproj
COPY ServiceA/ ServiceA/
RUN dotnet publish ServiceA/ServiceA.csproj -c Release -o /app/publish --no-restore
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "ServiceA.dll"]
