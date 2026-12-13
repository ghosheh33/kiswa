FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY Kiswa.csproj ./
RUN dotnet restore Kiswa.csproj
COPY . ./
RUN dotnet publish Kiswa.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app ./
ENV PORT=10000
EXPOSE 10000
CMD ["sh", "-c", "dotnet Kiswa.dll --urls http://0.0.0.0:${PORT} --DemoPassword=kiswa2026"]
