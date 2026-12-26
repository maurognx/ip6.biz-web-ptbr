# ip6.biz

IPv6 connectivity test and networking toolbox

## Installation
- `cd /path/to/cloned/repo`
- `git submodule init`
- `git submodule update`
- `dotnet publish ip6.biz-web.csproj -o publish`
- set up systemd service like below
- set up caddy like below
- set up the following subdomain-dns records and zones
	+ `v4` - A to server IPv4 only
	+ `v6` - AAAA to server IPv6 only
	+ `any` - both A and AAAA
	+ `f4` - AAAA only
	+ `f6` - A only
	+ `f6` - A only
	+ `z4` - zone with IPv4 nameservers and glues only
		* `v4` and `v6` like above
	+ `z6` - zone with IPv4 nameservers and glues only
		* `v4` and `v6` like above
- replace all occurrences of `ip6.biz` (don't forget `Access-Control-Allow-Origin` in the nginx config!)

### Example systemd config
```systemd
[Unit]
Description=ip6.biz-web
Wants=network-online.target
After=network-online.target

[Service]
User=ip6biz
Group=ip6biz
WorkingDirectory=/opt/ip6.biz-web/publish
Environment=ASPNETCORE_URLS='http://*:18460'
Environment=ASPNETCORE_ENVIRONMENT=Production
ExecStart=/opt/ip6.biz-web/publish/ip6.biz-web
Type=simple
TimeoutStopSec=20

Restart=on-failure
KillMode=control-group

[Install]
WantedBy=multi-user.target
```

### Example caddy config
```caddyfile
&(ip6.biz-handler) {
        rewrite / /plain
        header Access-Control-Allow-Origin https://ip6.biz
        reverse_proxy :18460
}

ip6.biz {
        @curl header User-Agent curl*
        redir @curl https://any.ip6.biz permanent

        reverse_proxy :18460
}

(ip6.biz) {
        bind {args[:]}
        invoke ip6.biz-handler
}

any.ip6.biz {
        import ip6.biz 88.99.139.92 [2a01:4f8:10a:23a7::1]
}

v4.ip6.biz f6.ip6.biz v4.z4.ip6.biz v4.z6.ip6.biz {
        import ip6.biz 88.99.139.92
}

v6.ip6.biz f4.ip6.biz v6.z4.ip6.biz v6.z6.ip6.biz {
        import ip6.biz [2a01:4f8:10a:23a7::666]
}
```