# See https://aka.ms/customizecontainer to learn how to customize your debug container and how Visual Studio uses this Dockerfile to build your images for faster debugging.

# This stage is used when running from VS in fast mode (Default for Debug configuration)
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081


# This stage is used to build the service project
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["Presentation/PieceOfCake.WebApi/PieceOfCake.WebApi.csproj", "Presentation/PieceOfCake.WebApi/"]
COPY ["Core/PieceOfCake.Application/PieceOfCake.Application.csproj", "Core/PieceOfCake.Application/"]
COPY ["Core/PieceOfCake.Core/PieceOfCake.Core.csproj", "Core/PieceOfCake.Core/"]
COPY ["Core/PieceOfCake.Contracts/PieceOfCake.Contracts.csproj", "Core/PieceOfCake.Contracts/"]
COPY ["Infrastructure/PieceOfCake.DAL/PieceOfCake.DAL.csproj", "Infrastructure/PieceOfCake.DAL/"]
COPY ["Presentation/PieceOfCake.Client/PieceOfCake.Client.csproj", "Presentation/PieceOfCake.Client/"]
COPY ["Presentation/PieceOfCake.Web/PieceOfCake.Web.csproj", "Presentation/PieceOfCake.Web/"]
RUN dotnet restore "./Presentation/PieceOfCake.WebApi/PieceOfCake.WebApi.csproj"
COPY . .
WORKDIR "/src/Presentation/PieceOfCake.WebApi"
RUN dotnet build "./PieceOfCake.WebApi.csproj" -c $BUILD_CONFIGURATION -o /app/build

# This stage is used to publish the service project to be copied to the final stage
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./PieceOfCake.WebApi.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false
# The picture library also brings its files for Windows, Mac and other processors, which are hundreds of MB.
RUN find /app/publish/runtimes -name "libSkiaSharp*" ! -path "*/linux-x64/*" ! -path "*/linux-arm64/*" -delete

# This stage is used in production or when running from VS in regular mode (Default when not using the Debug configuration)
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "PieceOfCake.WebApi.dll"]