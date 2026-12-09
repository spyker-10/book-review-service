# Build context: repository root
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo

COPY nuget.config Directory.Build.props .editorconfig ./
COPY src/BookReviews.Core/BookReviews.Core.csproj src/BookReviews.Core/
COPY src/BookReviews.Infrastructure/BookReviews.Infrastructure.csproj src/BookReviews.Infrastructure/
COPY src/BookReviews.Api/BookReviews.Api.csproj src/BookReviews.Api/
RUN dotnet restore src/BookReviews.Api/BookReviews.Api.csproj

COPY src/ src/
RUN dotnet publish src/BookReviews.Api/BookReviews.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "BookReviews.Api.dll"]
