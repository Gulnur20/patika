# Patika API imajı. İki aşama: önce SDK ile derle, sonra sadece çalışma zamanını içeren
# küçük bir imaja kopyala (derleyici, kaynak kod, testler son imajda yok).
#
#   docker build -t patika-api ./backend

# ─── 1) Derleme ─────────────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Önce sadece proje dosyaları: kod değişse de paketler değişmediyse "restore" katmanı
# önbellekten gelir, her derlemede NuGet'ten yeniden indirilmez.
COPY src/Patika.Domain/Patika.Domain.csproj src/Patika.Domain/
COPY src/Patika.Application/Patika.Application.csproj src/Patika.Application/
COPY src/Patika.Infrastructure/Patika.Infrastructure.csproj src/Patika.Infrastructure/
COPY src/Patika.Api/Patika.Api.csproj src/Patika.Api/
RUN dotnet restore src/Patika.Api/Patika.Api.csproj

COPY src/ src/
RUN dotnet publish src/Patika.Api/Patika.Api.csproj -c Release --no-restore -o /app

# ─── 2) Çalışma ─────────────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .

# Güvenlik: root değil, imajın hazır "app" kullanıcısıyla çalış.
USER $APP_UID

# .NET 8+ imajları varsayılan olarak 8080'i dinler.
EXPOSE 8080
ENTRYPOINT ["dotnet", "Patika.Api.dll"]
