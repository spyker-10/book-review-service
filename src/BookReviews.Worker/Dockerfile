# Build context: repository root
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo

COPY nuget.config Directory.Build.props .editorconfig ./
COPY src/BookReviews.Core/BookReviews.Core.csproj src/BookReviews.Core/
COPY src/BookReviews.Infrastructure/BookReviews.Infrastructure.csproj src/BookReviews.Infrastructure/
COPY src/BookReviews.Worker/BookReviews.Worker.csproj src/BookReviews.Worker/
RUN dotnet restore src/BookReviews.Worker/BookReviews.Worker.csproj

COPY src/ src/
RUN dotnet publish src/BookReviews.Worker/BookReviews.Worker.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "BookReviews.Worker.dll"]
