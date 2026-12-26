# ip6.biz-web (Versão em Português — PT-BR)

> **Demo funcional no ar:** [https://ip6.mauro.pro.br](https://ip6.mauro.pro.br)

Aplicação web em **ASP.NET Core / Blazor (.NET 10.0)** para testes completos de conectividade **IPv4 / IPv6**, diagnóstico de **DNS** (NSv4 / NSv6), medição de **fallback do navegador** (*Happy Eyeballs*), teste de **ICMPv6** e **caixa de ferramentas IPv6**.

Projeto originalmente criado por **Laura Hausmann (Zotan)** ([git.ztn.sh/zotan/ip6.biz-web](https://git.ztn.sh/zotan/ip6.biz-web)), adaptado, corrigido para execução em containers LXC e traduzido para Português (`pt-BR`).

---

## Funcionalidades

### 1. Teste de Conectividade (`/`)
- **Conectividade IPv4 e IPv6**: detecta suporte, endereço público, hostname (DNS reverso), provedor (ASN) e país via MaxMind GeoLite2.
- **ICMPv6**: testa se pacotes ICMPv6 chegam até o cliente (e mede o RTT).
- **Navegador**: identifica qual protocolo é usado por padrão (`any.<dominio>`) e mede o tempo de *fallback* para o outro protocolo (`f4.<dominio>` / `f6.<dominio>`).
- **DNS Dual-Stack**: testa resolução e acesso através de servidores DNS somente IPv4 (`z4`) e somente IPv6 (`z6`).
- **Detecção de Redes Internas e CGNAT**: identifica faixas privadas (`RFC 1918`, `ULA fc00::/7`, `Link-Local`, `Loopback`) como **Rede Interna** e `100.64.0.0/10` (`RFC 6598`) como **CGNAT**, exibindo a bandeira `_united-nations.png`.

### 2. Ferramentas IPv6 (`/tools`)
Executadas 100% no navegador:
- Expandir e comprimir endereços IPv6
- Gerador de sub-rede aleatória (ex: `/64` dentro de `fd00::/8`)
- Gerador de registro reverso PTR (`ip6.arpa`)
- Conversor **MAC ↔ EUI-64**
- Calculadora de sub-rede IPv6 (faixa de endereços e contagem de `/64` e `/48`)

### 3. Endpoints de API / CLI
- `GET /info` — JSON com `address`, `country` e `asn`
- `GET /hostname` — JSON com lookup DNS reverso (`status`, `response`)
- `GET /proto` — JSON indicando `"4"` ou `"6"`
- `GET /icmp` — JSON com resultado do ping ICMP (`status`, `rtt`)
- `GET /plain` — resumo em JSON (`address`, `hostname`, `asn`), usado também por acessos via `curl`

---

## Melhorias incluídas nesta versão

- **Tradução completa para Português (`pt-BR`)**: interface Razor, popovers explicativos, mensagens JavaScript, páginas de erro e respostas da API.
- **Compatibilidade com LXC / `systemd` no GeoIP (`GeoIPWrapper.cs`)**: alteração do `DatabaseReader` para `FileAccessMode.Memory`, evitando erro de criação de `Mutex` (`/tmp/.dotnet/shm`) em usuários de serviço sem `HOME`.
- **Tratamento nativo de RFC 1918 / ULA / CGNAT (`Startup.cs`)**: identificação automática sem depender de alterações manuais nos arquivos `.mmdb`.

---

## Pré-requisitos para Implantação (Linux / LXC)

- **Sistema**: Debian 12/13 ou Ubuntu 24.04 (Dual-Stack: IPv4 e IPv6 públicos roteáveis).
- **Portas abertas**: `53` (UDP/TCP para subzonas `z4`/`z6`), `80` (TCP) e `443` (TCP).
- **.NET 10 SDK**
- **Caddy 2.7+** (proxy reverso com emissão automática de certificados Let's Encrypt)
- **NSD** (servidor DNS autoritativo leve para as subzonas `z4` e `z6`)
- **MaxMind GeoLite2** (`GeoLite2-Country.mmdb` e `GeoLite2-ASN.mmdb` em `/var/lib/GeoIP/`)

---

## Guia de Instalação

### 1. Instalar dependências e .NET 10

```bash
apt update && apt install -y curl git unzip caddy nsd dnsutils geoipupdate

curl -fsSL https://dot.net/v1/dotnet-install.sh -o dotnet-install.sh
bash dotnet-install.sh --channel 10.0 --install-dir /usr/share/dotnet
ln -sf /usr/share/dotnet/dotnet /usr/bin/dotnet
```

### 2. Configurar GeoLite2 (`/etc/GeoIP.conf`)

Crie uma conta gratuita na MaxMind, gere uma *License Key* e configure `/etc/GeoIP.conf`:

```ini
AccountID SEU_ACCOUNT_ID
LicenseKey SUA_LICENSE_KEY
EditionIDs GeoLite2-Country GeoLite2-ASN
DatabaseDirectory /var/lib/GeoIP
```

Baixe as bases e automatize no `crontab -e`:

```bash
mkdir -p /var/lib/GeoIP
geoipupdate -v
chmod 644 /var/lib/GeoIP/*.mmdb
```

```cron
0 3 * * 3,6 /usr/bin/geoipupdate >/dev/null 2>&1
```

### 3. Preparar código-fonte, bandeiras e publicar

Ajuste o domínio desejado (substituindo `ip6.mauro.pro.br` pelo seu) em:
- `wwwroot/js/connectivity.js`
- `Components/Pages/Connectivity.razor`
- `Components/Pages/Tools.razor`
- `Caddyfile` (incluindo seu IPv4 e IPv6 nas diretivas `bind`)

Popule as bandeiras e publique em `/opt/ip6.biz-web/publish`:

```bash
cd /opt/ip6.biz-web

rm -rf wwwroot/img/flags /tmp/flags
git clone --depth 1 https://github.com/gosquared/flags.git /tmp/flags
mkdir -p wwwroot/img/flags
cp /tmp/flags/flags/flags-iso/flat/24/*.png wwwroot/img/flags/
rm -rf /tmp/flags

dotnet publish ip6.biz-web.csproj -c Release -o /opt/ip6.biz-web/publish
```

### 4. Configurar o serviço `systemd` (`ip6.biz-web`)

```bash
useradd -r -s /usr/sbin/nologin ip6biz
chown -R ip6biz:ip6biz /opt/ip6.biz-web
```

Crie `/etc/systemd/system/ip6.biz-web.service`:

```ini
[Unit]
Description=ip6.biz-web
Wants=network-online.target
After=network-online.target

[Service]
User=ip6biz
Group=ip6biz
WorkingDirectory=/opt/ip6.biz-web/publish
Environment=ASPNETCORE_URLS=http://127.0.0.1:18460
Environment=ASPNETCORE_ENVIRONMENT=Production
ExecStart=/opt/ip6.biz-web/publish/ip6.biz-web
Type=simple
TimeoutStopSec=20
Restart=on-failure
KillMode=control-group

[Install]
WantedBy=multi-user.target
```

*(Para o endpoint `/icmp` funcionar sem root na LXC, habilite `net.ipv4.ping_group_range="0 2147483647"` via sysctl ou aplique `setcap cap_net_raw+ep /opt/ip6.biz-web/publish/ip6.biz-web`.)*

```bash
systemctl daemon-reload
systemctl enable --now ip6.biz-web
```

### 5. Configurar DNS (Painel Principal + NSD para `z4` e `z6`)

No painel DNS do seu domínio principal:
- `ip6` → `A` (`<IPv4>`) e `AAAA` (`<IPv6>`)
- `any.ip6` → `A` (`<IPv4>`) e `AAAA` (`<IPv6>`)
- `v4.ip6` → somente `A` (`<IPv4>`)
- `v6.ip6` → somente `AAAA` (`<IPv6>`)
- `f4.ip6` → somente `AAAA` (`<IPv6>`)
- `f6.ip6` → somente `A` (`<IPv4>`)
- `ns1.z4.ip6` → somente `A` (`<IPv4>`) e `z4.ip6` → `NS ns1.z4.ip6.<seu-dominio>.`
- `ns1.z6.ip6` → somente `AAAA` (`<IPv6>`) e `z6.ip6` → `NS ns1.z6.ip6.<seu-dominio>.`

*(Se usar Cloudflare, mantenha todos os registros com **Proxy desativado / nuvem cinza**.)*

Configure `/etc/nsd/nsd.conf` e os arquivos de zona em `/etc/nsd/zones/` para responder por `z4` e `z6`, e copie o `Caddyfile` deste repositório para `/etc/caddy/Caddyfile`.

### 6. Proteção para boot em LXC (DAD IPv6)

Em containers LXC, o endereço IPv6 pode levar ~1–2s após o boot para sair do estado *tentative* (DAD). Para evitar que `caddy` e `nsd` falhem com `Cannot assign requested address` ao reiniciar a LXC, adicione *overrides* de `Restart=on-failure`:

```bash
mkdir -p /etc/systemd/system/caddy.service.d /etc/systemd/system/nsd.service.d

cat <<'EOF' > /etc/systemd/system/caddy.service.d/override.conf
[Unit]
StartLimitIntervalSec=0

[Service]
Restart=on-failure
RestartSec=3
EOF

cat <<'EOF' > /etc/systemd/system/nsd.service.d/override.conf
[Unit]
StartLimitIntervalSec=0

[Service]
Restart=on-failure
RestartSec=3
EOF

systemctl daemon-reload
systemctl enable --now nsd caddy
```

---

## Licença

Este projeto é distribuído sob os termos da licença original presente no arquivo [`LICENSE`](LICENSE) (*Be Gay, Do Crimes License* — licença permissiva nos moldes da MIT, `Copyright (c) 2021 Laura Hausmann`), que autoriza livre uso, cópia, modificação, publicação e distribuição mediante a manutenção do aviso de copyright e da licença original.

---

## Agradecimentos e Créditos

- **Criação do software original**: agradecimento especial à **Laura Hausmann (Zotan)** ([https://zotan.pw](https://zotan.pw) | [git.ztn.sh/zotan/ip6.biz-web](https://git.ztn.sh/zotan/ip6.biz-web)) pelo excelente trabalho na concepção e desenvolvimento da ferramenta original.
- **Tradução e atualização para Português (`pt-BR`)**: **Mauro Paes Correa** — [mauro@gnx.com.br](mailto:mauro@gnx.com.br) — [https://mauro.pro.br](https://mauro.pro.br).
