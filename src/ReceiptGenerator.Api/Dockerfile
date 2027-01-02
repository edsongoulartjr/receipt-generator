FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ReceiptGenerator.sln ./
COPY src/ReceiptGenerator.Domain/ReceiptGenerator.Domain.csproj src/ReceiptGenerator.Domain/
COPY src/ReceiptGenerator.Application/ReceiptGenerator.Application.csproj src/ReceiptGenerator.Application/
COPY src/ReceiptGenerator.Infrastructure/ReceiptGenerator.Infrastructure.csproj src/ReceiptGenerator.Infrastructure/
COPY src/ReceiptGenerator.Api/ReceiptGenerator.Api.csproj src/ReceiptGenerator.Api/
# ReadyToRun: já sai compilado para o Linux do Render, que tem pouca CPU para compilar ao iniciar
RUN dotnet restore src/ReceiptGenerator.Api/ReceiptGenerator.Api.csproj -r linux-x64 -p:PublishReadyToRun=true
COPY . .
RUN dotnet publish src/ReceiptGenerator.Api/ReceiptGenerator.Api.csproj -c Release -o /out --no-restore -r linux-x64 --self-contained false -p:PublishReadyToRun=true
# Sem as fontes a API sobe, mas não gera recibos: melhor falhar aqui do que publicar assim
RUN test -f /out/runtimes/any/native/LatoFont/Lato-Regular.ttf

FROM runtime AS final
WORKDIR /app
COPY --from=build /out .
EXPOSE 8080
ENTRYPOINT ["dotnet", "ReceiptGenerator.Api.dll"]
