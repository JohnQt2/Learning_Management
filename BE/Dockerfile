# Backend LMS-AI: build bằng .NET SDK 10, chạy bằng ASP.NET runtime 10.
# Build context là thư mục BE (xem docker-compose.yml ở gốc repo).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish Services/Core/LMS.Core.API/LMS.Core.API.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "LMS.Core.API.dll"]
