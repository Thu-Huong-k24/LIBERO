# Image cho LIBERO.Api (BE-401). Build từ thư mục gốc repo:
#   docker build -t libero-api .
# Không chứa secret: truyền Jwt__Key và ConnectionStrings__Default bằng biến môi trường lúc chạy.

FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src

# Chép riêng tệp .csproj trước để lớp restore được cache khi chỉ đổi mã nguồn.
COPY src/LIBERO.Contracts/LIBERO.Contracts.csproj src/LIBERO.Contracts/
COPY src/LIBERO.Api/LIBERO.Api.csproj src/LIBERO.Api/
RUN dotnet restore src/LIBERO.Api/LIBERO.Api.csproj

COPY src/LIBERO.Contracts/ src/LIBERO.Contracts/
COPY src/LIBERO.Api/ src/LIBERO.Api/
RUN dotnet publish src/LIBERO.Api/LIBERO.Api.csproj -c Release -o /app --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS final
WORKDIR /app
COPY --from=build /app .

ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_gcServer=0 \
    TZ=UTC
EXPOSE 8080

# Chạy bằng người dùng không phải root (image aspnet có sẵn user "app").
USER $APP_UID

# /health không cần token (xem Program.cs). Alpine có busybox wget.
HEALTHCHECK --interval=30s --timeout=3s --start-period=15s --retries=3 \
    CMD wget -qO- http://127.0.0.1:8080/health >/dev/null || exit 1

ENTRYPOINT ["dotnet", "LIBERO.Api.dll"]
