FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["Infrastructure/PieceOfCake.DbMigrator/PieceOfCake.DbMigrator.csproj", "Infrastructure/PieceOfCake.DbMigrator/"]
COPY ["Infrastructure/PieceOfCake.DAL/PieceOfCake.DAL.csproj", "Infrastructure/PieceOfCake.DAL/"]
COPY ["Core/PieceOfCake.Core/PieceOfCake.Core.csproj", "Core/PieceOfCake.Core/"]
RUN dotnet restore "./Infrastructure/PieceOfCake.DbMigrator/PieceOfCake.DbMigrator.csproj"
COPY . .
RUN dotnet publish "./Infrastructure/PieceOfCake.DbMigrator/PieceOfCake.DbMigrator.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:11.0 AS final
USER $APP_UID
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "PieceOfCake.DbMigrator.dll"]
