#!/bin/sh
# Call of Duty: Warzone GRE 1.2
set -eu
umask 077
export PATH=/usr/sbin:/usr/bin:/sbin:/bin
D=/etc/warzone-gre
SELF=$D/setup
W=/usr/sbin/wz18
G=/etc/wz18
F=/usr/share/nftables.d/chain-pre
fail(){ echo "Ошибка. $*" >&2;exit 1; }
say(){ echo "$*" >&2; }
ask(){
 if [ -n "${WZ_GUI:-}" ];then
   case "$1" in
     *"[y/N]"|*"[да/нет]") printf '%s YES %s\n' "$WZ_GUI" "$1" >&2;;
     *) printf '%s ASK %s\n' "$WZ_GUI" "$1" >&2;;
   esac
 else printf '%s ' "$1" >&2;fi
 IFS= read -r answer || exit 1
}
wz_confirm_connection(){
 if [ -n "${WZ_GUI:-}" ];then printf '%s KEEP\n' "$WZ_GUI" >&2;fi
 IFS= read -r -t 75 answer
}
yes(){ ask "$1 [y/N]";case "$answer" in y|Y|да|Да) return 0;; *) return 1;;esac; }
need(){ for tool in "$@";do command -v "$tool" >/dev/null || fail "Требуется $tool";done; }
field(){ ask "$1 [$2]";[ -n "$answer" ] || answer=$2; }
interface(){ case "$1" in ''|*[!A-Za-z0-9_.-]*|-*|.|..) fail 'Проверьте имя интерфейса.';;esac;[ "${#1}" -le 15 ] && [ -d "/sys/class/net/$1" ] || fail "Нет интерфейса $1"; }
public(){
 ipv4 "$1" && printf '%s\n' "$1"|awk -F '[.]' '$1==10 || ($1==172 && $2>=16 && $2<=31) || ($1==100 && $2>=64 && $2<=127) || ($1==192 && $2==168) || ($1==198 && ($2==18 || $2==19)){exit 1}' || fail 'Требуется публичный IPv4.'
}
localip(){ ip -4 -o addr show dev "$1" | awk 'NR==1{split($4,a,"/");print a[1]}'; }
client(){
 ask 'IPv4 игрового ПК в LAN?';pc=$answer;ipv4 "$pc" || fail 'Проверьте IP.'
 field 'Локальный UDP-порт игры' 3074;port=$answer
 case "$port" in ''|*[!0-9]*|0*) fail 'Ошибка порта.';;esac
 [ "$port" -le 65535 ] || fail 'Ошибка порта.'
}
render_files(){
 while read -r file;do
   sed -e "s/@PL@/$pl/g;s/@DE@/$de/g;s/@WAN@/$wan/g;s/@PC@/$pc/g;s/@MAC@/$mac/g;s/@PORT@/$port/g;s/@LAN@/$lan/g;s/@IF@/$nic/g;s/@TAG@/$tag/g;s/@SITE@/$site/g;s/@NET@/$net/g;s/@MTU@/$mtu/g" "$T/src/$file" >"$T/out/$file"
   case "$file" in *.nft|*.service) :;; *) sh -n "$T/out/$file";; esac
 done <"$T/names"
}
mtu_input(){
 max=$(($(cat "/sys/class/net/$nic/mtu")-24))
 [ "$max" -le 1476 ] || max=1476
 field 'MTU GRE (одинаковый на всех узлах)' "$max";mtu=$answer
 case "$mtu" in ''|*[!0-9]*|0*) fail MTU;; esac
 [ "$mtu" -ge 1280 ] && [ "$mtu" -le "$max" ] || fail "MTU 1280–$max"
}
network(){
 nic=$(ip -4 route show default |awk 'NR==1{for(i=1;i<NF;i++)if($i=="dev")print $(i+1)}')
 field 'Физический L3-интерфейс с публичным IPv4' "$nic";nic=$answer;interface "$nic"
 field 'Публичный IPv4 этого узла' "$(localip "$nic")";local_addr=$answer;public "$local_addr"
 [ "$(localip "$nic")" = "$local_addr" ] || fail 'Нужен основной адрес интерфейса без NAT.'
}
save_setup(){
 mkdir -p "$D";chmod 700 "$D"
 cp "$0" "$SELF.tmp";chmod 700 "$SELF.tmp";mv "$SELF.tmp" "$SELF"
}
vps(){
 need ip nft iptables systemctl
 network
 pl=$local_addr
 ask 'Роль VPS (pl или de)?';site=$answer
 case "$site" in pl)net=208;;de)net=209;;*)fail 'Роль pl или de.';;esac
 ask 'Публичный IPv4 домашнего роутера?';wan=$answer;public "$wan"
 [ "$wan" != "$pl" ] || fail 'Адреса совпадают.'
 client;mtu_input
 v=/usr/local/sbin/wz18
 unit=/etc/systemd/system/wz18.service
 if { [ -e "$v" ] || [ -e "$unit" ]; };then
   [ -f "$D/vps-$site" ] || fail 'Уже есть сторонняя установка wz18. Она сохранена.'
 fi
 printf '%s\n' vps wz18.service >"$T/names"
 render_files
 sed -n '/^table inet /,/^EOF$/{ /^EOF$/!p; }' "$T/out/vps"|sed "s/\\\$dev/wz18$site/g;s/\\\$wan/$wan/g;s/\\\$pl/$pl/g;s/\\\$pc/$pc/g;s/\\\$outer/47/g;s/table inet wz18$site/table inet wz_test_$$/" >"$T/verify"
 grep -q '^table inet' "$T/verify"
 nft -c -f "$T/verify"
 say "VPS $site $pl ($nic) ↔ $wan, ПК $pc UDP $port, MTU $mtu"
 if [ -e "$D/router" ];then fail "На этом узле уже установлен роутер.";fi
 if [ ! -e "$D/vps-$site" ];then
   [ ! -e "/sys/class/net/wz18$site" ] || fail 'Интерфейс занят.'
   if nft list table inet "wz18$site" >/dev/null 2>&1 || [ -n "$(ip route show "$pc/32")" ] || [ -n "$(ip route show "10.253.$net.0/30")" ];then fail 'Конфликт таблицы или маршрутов.';fi
 fi
 [ "$cmd" = plan-vps ] && return 0
 yes 'Установить GRE, SNAT и правила фильтрации на этом VPS?' || exit 0
 save_setup
 mkdir -p /usr/local/sbin
 if [ -e "$v" ];then
   cp -p "$v" "$D/vps.old";cp -p "$unit" "$D/unit.old"
   systemctl stop wz18
 fi
 install -m 700 "$T/out/vps" "$v"
 install -m 644 "$T/out/wz18.service" "$unit"
 touch "$D/vps-$site"
 systemctl daemon-reload
 if ! systemctl enable --now wz18 || ! systemctl is-active --quiet wz18;then
   systemctl disable --now wz18 || :
   if [ -f "$D/vps.old" ];then
     cp -p "$D/vps.old" "$v";cp -p "$D/unit.old" "$unit";systemctl daemon-reload;systemctl enable --now wz18
   else
     rm -f "$v" "$unit" "$D/vps-$site";systemctl daemon-reload
   fi
   fail 'Ошибка запуска. Проверьте journalctl -u wz18.'
 fi
 ip -br addr show "wz18$site"
}
ep_stop(){
 /etc/init.d/wz18-watch stop || return 1
 "$W" stop || return 1
}
ep_up(){
 rm -f /tmp/wz19.cache /tmp/wz19.samples /tmp/wz19.live
 fw4 reload || return 1
 "$W" up || return 1
 /etc/init.d/wz18-watch start || return 1
}
ep_verify(){
 if [ "$site" = pl ];then live_url || return 1;fi
 if [ "$(cat "$G/mode")" = direct ];then
   ping -I "wz18$site" -q -c 2 -W 2 "10.253.$net.1" >/dev/null || return 1
 fi
 "$W" ready
}
change(){
 [ -f "$G/duo" ] && [ -x "$W" ] || fail 'GRE не установлен.'
 if [ "$cmd" = plan-change ];then B=$T/ep;else ep_lock;fi
 if [ "$cmd" = back ];then ep_back;return;fi
 ep_prepare
 pl=$(sed -n 's/^pl=//p' "$W");de=$(sed -n 's/^de=//p' "$G/duo")
 say "VPS 1 $pl, VPS 2 $de"
 ask 'Сменить pl или de?';site=$answer
 case "$site" in pl)oldip=$pl;net=208;id=18;;de)oldip=$de;net=209;id=19;;*)fail 'Нужна роль pl или de.';;esac
 ipv4 "$oldip" || fail 'Такой VPS не настроен.'
 ask 'Новый IPv4 подготовленного VPS?';new=$answer;public "$new"
 [ "$new" != "$pl" ] && [ "$new" != "$de" ] && [ "$new" != "$(sed -n 's/^wan=//p' "$W")" ] || fail 'Адрес занят.'
 for path in "$W" "$G/duo" "$G/game.nft" "$G/measure" "$F/input/$id-wz18.nft" "$G/snapshot";do
   [ "$path" != "$G/snapshot" ] || [ -f "$path" ] || continue
   if grep -Fq "$oldip" "$path";then
     ep_file "$path"
     awk -v a="$oldip" -v b="$new" '{s=$0; r="";while(i=index(s,a)){pre=substr(s,1,i-1);s=substr(s,i+length(a));r=r pre ((pre~/[0-9.]$/ || s~/^[0-9.]/)?a:b)}print r s}' "$path" >"$T/after/$f"
     case "$f" in *.nft) :;;*) ash -n "$T/after/$f";;esac
   fi
 done
 [ -s "$T/after/$id-wz18.nft" ] && [ -s "$T/after/game.nft" ] || fail 'Не распознаны правила GRE.'
 sed "s/^table inet wz18game/table inet wz_test_$$/" "$T/after/game.nft"|nft -c -f -
 if [ "$site" = pl ];then
   section=$(sed -n 's/.*@.tag="\([A-Za-z0-9_]*\)-out".*/\1/p' "$W"|head -1)
   if [ -f "$G/tag" ];then section=$(cat "$G/tag");fi
   ep_file "$U";stage_url
   [ "$old" = "$pl" ] || fail 'IP секции отличается от первого GRE.'
   cat "$T/config/podkop" >"$T/after/podkop"
 fi
 say "GRE $site $oldip → $new. AmneziaWG, DNS, настройки VPS и SSH не меняются."
 [ "$cmd" = plan-change ] && return 0
 [ ! -e /tmp/wz18.paused ] || fail 'Сначала запустите службу.'
 save_setup
 ep_apply
}

# Изменение адреса без передачи ссылки с паролем в аргументах процессов.
U=/etc/config/podkop
ipv4(){
 printf '%s\n' "$1" | awk -F '[.]' 'NR!=1 || NF!=4 {exit 1}
 {for(i=1;i<=4;i++)if($i!~/^(0|[1-9][0-9]?[0-9]?)$/ || $i+0>255)exit 1
 if($1==0 || $1==127 || $1>=224 || ($1==169 && $2==254))exit 1}'
}
read_url(){
 case "$1" in ''|*[!A-Za-z0-9_]*) return 1;; esac
 [ "$(uci -q get "podkop.$1.connection_type")" = proxy ] &&
 [ "$(uci -q get "podkop.$1.proxy_config_type")" = url ] || return 1
 url=$(uci -q get "podkop.$1.proxy_string") || return 1
 case "$url" in hysteria2://*@*|hy2://*@*|vless://*@*|trojan://*@*|tuic://*@*) :;; *) return 1;; esac
 case "$url" in *"'"*|*'\'*|*[[:space:]]*) return 1;; esac
 tailpart=${url#*@}
 old=${tailpart%%:*}
 case "$old" in ''|*[!A-Za-z0-9_.-]*) return 1;; esac
 rest=${tailpart#*:}
 port=${rest%%[/?#]*}
 case "$port" in ''|*[!0-9]*) return 1;; esac
 [ "$port" -gt 0 ] && [ "$port" -le 65535 ] || return 1
 jq -e --arg tag "$1-out" --arg host "$old" --argjson port "$port" 'any(.outbounds[]; .tag==$tag and .server==$host and .server_port==$port)' "$CFG" >/dev/null
}
isolated(){ uci -q -c "$T/config" -C "$T/overlay" -t "$T/delta" "$@"; }
stage_url(){
 [ -f "$U" ] && [ ! -L "$U" ] && [ -z "$(uci changes podkop)" ] || fail 'Проверьте конфигурацию и завершите изменения LuCI.'
 read_url "$section" || fail 'Нужна активная секция proxy с поддерживаемой URL-ссылкой.'
 [ "$old" != "$new" ] || fail 'Этот адрес уже установлен.'
 if ! ipv4 "$old";then
   printf '%s\n' "${url%%#*}" | grep -Eq '[?&]sni=[^&]+' || fail 'Для домена сначала задайте явный SNI в настройках секции.'
 fi
 mkdir "$T/config" "$T/overlay" "$T/delta"
 cp "$U" "$T/config/podkop"
 updated="${url%%@*}@$new:$rest"
 printf "set podkop.%s.proxy_string='%s'\ncommit podkop\n" "$section" "$updated" | isolated batch >/dev/null 2>&1 || fail 'Не удалось подготовить копию UCI.'
 [ "$(isolated get "podkop.$section.proxy_string")" = "$updated" ] || fail 'Ошибка проверки ссылки.'
 jq --arg tag "$section-out" --arg ip "$new" '(.outbounds[]|select(.tag==$tag).server)=$ip' "$CFG" >"$T/check.json"
 sing-box check -c "$T/check.json" >"$T/log" 2>&1 || fail 'sing-box отклонил адрес.'
 say "$section  $old → $new  (порт $port)"
 unset url updated rest tailpart
}
live_url(){
 pidof sing-box >/dev/null && nft list chain inet PodkopTable proxy >/dev/null 2>&1 &&
 jq -e --arg tag "$section-out" --arg ip "$new" 'any(.outbounds[]; .tag==$tag and .server==$ip)' "$CFG" >/dev/null
}
ep_start(){
 umask 077
 T=$(mktemp -d /tmp/pp-vps.XXXXXX)
 trap 'case "$T" in /tmp/pp-vps.??????) rm -rf "$T";; esac' EXIT
 CFG=/etc/sing-box/config.json
 if command -v uci >/dev/null;then CFG=$(uci -q get podkop.settings.config_path || echo /etc/sing-box/config.json);fi
 B=$D/endpoint
}
ep_lock(){
 mkdir -p "$B";chmod 700 "$B"
 exec 9>/var/lock/podkop-ports-vps.lock
 flock -n 9 || fail 'Уже идёт смена адреса.'
}
ep_prepare(){
 [ ! -e "$B/armed" ] && [ ! -e "$B/rolling" ] || fail 'Незавершённая операция. Проверьте откат.'
 mkdir "$T/before" "$T/after"
 : >"$T/files"
}
ep_file(){
 [ -f "$1" ] && [ ! -L "$1" ] || fail "Неподдерживаемый путь $1"
 f=${1##*/}
 cp -p "$1" "$T/before/$f"
 cp -p "$1" "$T/after/$f"
 echo "$1" >>"$T/files"
}
ep_copy(){
 while read -r dst;do
   cp -p "$1/${dst##*/}" "$dst.pp-vps" || return 1
   mv -f "$dst.pp-vps" "$dst" || return 1
 done <"$B/files"
}
ep_reload(){
 if grep -Fxq "$U" "$B/files";then
   /usr/bin/podkop reload 8>&- 9>&- >"$T/log" 2>&1 || return 1
 fi
}
ep_hash(){
 while read -r path;do sha256sum "$path" || return 1;done <"$B/files"
}
ep_restore(){
 [ "$(cat "$B/armed" 2>/dev/null)" = "$1" ] && mv "$B/armed" "$B/rolling" || exit 1
 ep_stop
 ep_copy "$B" || fail 'Ошибка восстановления файлов.'
 ep_reload || fail 'Проверьте запуск Podkop после возврата файлов.'
 ep_up || fail 'Проверьте запуск после возврата файлов.'
 rm -f "$B/hash" "$B/rolling"
 say 'Предыдущие файлы возвращены. Проверьте связь.'
}
ep_back(){
 if [ -e "$B/armed" ];then
   yes 'Применение прервано. Восстановить файлы?' || exit 0
   ep_restore "$(cat "$B/armed")"
   return
 fi
 if [ ! -e "$B/rolling" ];then
   [ -s "$B/hash" ] && sha256sum -c "$B/hash" >/dev/null 2>&1 || fail 'Копии нет или файлы изменились.'
 fi
 [ -z "$(uci changes podkop)" ] || fail 'Есть изменения в LuCI.'
 yes 'Вернуть предыдущие файлы и перезапустить затронутые службы?' || exit 0
 echo "back-$$" >"$B/armed"
 ep_restore "back-$$"
}
ep_apply(){
 say 'Используйте SSH из LAN. Закройте игру. Проверьте новый VPS и сертификат. Соединения прервутся.'
 yes 'Применить указанные изменения сейчас?' || exit 0
 [ -z "$(uci changes podkop)" ] || fail 'Изменения LuCI. Повторите.'
 rm -f "$B/hash"
 while read -r path;do
   f=${path##*/}
   cmp "$path" "$T/before/$f" >/dev/null || fail "Изменился $path"
   cp -p "$path" "$B/$f"
 done <"$T/files"
 cp "$T/files" "$B/files"
 token="$$-$(date +%s)"
 echo "$token" >"$B/armed"
 setsid sh -c 'i=0; while [ "$i" -lt 60 ];do sleep 3; [ "$(cat "$1/armed" 2>/dev/null)" = "$3" ] || exit 0; i=$((i+1)); done; exec "$2" _ep_timer "$3"' sh "$B" "$SELF" "$token" 8>&- 9>&- </dev/null >/dev/null 2>&1 &
 if ep_stop && ep_copy "$T/after" && ep_reload && ep_up && ep_verify;then
   say 'Проверьте трафик. Введите OK в течение 75 секунд для сохранения.'
   if wz_confirm_connection && [ "$answer" = OK ];then
     [ "$(cat "$B/armed")" = "$token" ] || fail 'Таймер истёк.'
     ep_hash >"$B/hash"
     mv "$B/armed" "$B/confirmed"
     say 'Адрес сохранён.'
     return
   fi
 fi
 say 'Проверка или подтверждение не прошли. Откат.'
 ep_restore "$token"
 exit 1
}

router(){
 need nft fw4 ip jq uci flock traceroute ping sing-box
 [ -r /proc/net/nf_conntrack ] || fail 'Нет /proc/net/nf_conntrack.'
 network;wan=$local_addr
 field 'LAN-интерфейс ПК' br-lan;lan=$answer;interface "$lan"
 [ "$nic" != "$lan" ] || fail 'LAN и WAN совпадают.'
 client
 field 'MAC игрового ПК' "$(ip neigh show "$pc" dev "$lan"|awk '/lladdr/{print $5;exit}')";mac=$answer
 printf '%s\n' "$mac" |grep -Eq '^([0-9A-Fa-f]{2}:){5}[0-9A-Fa-f]{2}$' || fail 'Проверьте MAC.'
 ask 'Публичный IPv4 первого VPS (PL)?';pl=$answer;public "$pl"
 field 'IPv4 второго VPS (DE) или off' off;de=$answer
 if [ "$de" != off ];then public "$de";fi
 [ "$wan" != "$pl" ] && [ "$pl" != "$de" ] && [ "$wan" != "$de" ] || fail 'IP совпадают.'
 mtu_input
 ask 'Имя резервной секции Hysteria 2 в Podkop (без -out)?';tag=$answer
 case "$tag" in ''|*[!0-9A-Za-z_]*)fail 'Проверьте имя.';;esac
 jq -e --arg tag "$tag-out" --arg pl "$pl" --arg pc "$pc" --argjson port "$port" '
 any(.outbounds[]; .tag==$tag and .type=="hysteria2" and .server==$pl) and
 any(.route.rules[]; .outbound==$tag and .source_ip_cidr==$pc and .source_port==$port and .network=="udp")' "$CFG" >/dev/null || fail 'Сначала примените правило Podkop Ports для тех же PC, PL и UDP src.'
 nft list set inet PodkopTable interfaces |grep -Fq "\"$lan\"" || fail 'LAN не выбран в Podkop.'
 echo "wz18 duo game.nft reserve.nft measure snapshot watch wz18-watch init hotplug 18-in.nft 18-fw.nft" | tr ' ' '\n' >"$T/names"
 if [ "$de" = off ];then
   sed -i '/ip link del wz18de/s/ip link del wz18de/false/' "$T/src/wz18"
   sed -i 's/, @DE@ }/ }/g' "$T/src/game.nft"
   sed -i 's/route get @DE@ /route get 1.1.1.1 /g' "$T/src/wz18"
 else printf '%s\n' 19-in.nft 19-fw.nft >>"$T/names";fi
 render_files
 for file in game.nft reserve.nft;do
   sed "s/^table inet wz18game/table inet wz_test_$$/" "$T/out/$file"|nft -c -f -
 done
 for file in "$T"/out/*-in.nft "$T"/out/*-fw.nft;do
   case "$file" in *-in.nft) ch=input;;*)ch=forward;;esac
   echo "insert rule inet fw4 $ch $(cat "$file")" |nft -c -f -
 done
 say "WAN $nic $wan, LAN $lan $pc ($mac) UDP $port, PL $pl DE $de, HY2 $tag, MTU $mtu"
 for file in "$W" "$G" /etc/init.d/wz18 /etc/init.d/wz18-watch /etc/hotplug.d/iface/98-wz18 "$F"/input/1[89]-wz18.nft "$F"/forward/1[89]-wz18.nft /sys/class/net/wz18pl /sys/class/net/wz18de;do
   [ ! -e "$file" ] || fail "Уже существует $file. Для смены IP используйте change."
 done
 if nft list table inet wz18game >/dev/null 2>&1 || ip -4 rule show |grep -Eq '^(94|95|97|98):|lookup 1811[89]' || ip -4 route show table all|grep -Eq '10[.]253[.]20[89][.]|table 1811[89]';then fail 'Конфликт таблиц или маршрутов.';fi
 [ ! -e "$D/vps-pl" ] && [ ! -e "$D/vps-de" ] || fail 'Есть установка VPS.'
 grep -Fxq "$pc udp src $port $tag" /etc/podkop-ports/rules || fail 'Не найдено сохранённое правило Podkop Ports.'
 /usr/bin/podkop-ports status >/dev/null || fail 'Проверьте статус Podkop Ports.'
 [ "$cmd" = plan-router ] && return 0
 yes 'Включить GRE без шифрования и перезагрузить fw4? Работайте по LAN.' || exit 0
 save_setup
 mkdir -p "$G" "$F/input" "$F/forward"
 touch "$D/router"
 trap 'exit 1' HUP INT TERM
 trap 'if [ -f "$D/installing" ];then cleanup_router;fi; case "$T" in /tmp/pp-vps.??????) rm -rf "$T";;esac' EXIT
 touch "$D/installing"
 for file in duo game.nft reserve.nft measure watch snapshot;do cp "$T/out/$file" "$G/$file";done
 chmod 700 "$G/measure" "$G/watch" "$G/snapshot"
 echo "$tag" >"$G/tag"; echo direct >"$G/mode"; echo auto >"$G/preference"
 cp "$T/out/wz18" "$W"
 cp "$T/out/init" /etc/init.d/wz18
 cp "$T/out/wz18-watch" /etc/init.d/wz18-watch
 cp "$T/out/hotplug" /etc/hotplug.d/iface/98-wz18
 chmod 755 "$W" /etc/init.d/wz18 /etc/init.d/wz18-watch /etc/hotplug.d/iface/98-wz18
 for id in 18 19;do
   [ -s "$T/out/$id-in.nft" ] || continue
   cp "$T/out/$id-in.nft" "$F/input/$id-wz18.nft"
   cp "$T/out/$id-fw.nft" "$F/forward/$id-wz18.nft"
 done
 cat /proc/sys/net/netfilter/nf_conntrack_acct >"$D/acct"
 fw4 check
 fw4 reload
 /etc/init.d/wz18 start
 "$W" ready || fail 'Резерв Podkop не готов.'
 "$W" auto
 if [ "$de" != off ];then ping -I wz18de -q -c 2 -W 2 10.253.209.1 >/dev/null || fail 'Недоступен DE.';fi
 /etc/init.d/wz18 enable
 /etc/init.d/wz18-watch enable
 /etc/init.d/wz18-watch start
 say 'Проверьте сеть и введите OK в течение 75 секунд.'
 wz_confirm_connection && [ "$answer" = OK ] || fail 'Отмена установки.'
 rm -f "$D/installing"
 say 'Установлено. /usr/sbin/wz18 status'
}
cleanup_router(){
 [ -f "$D/router" ] || return 1
 for name in wz18-watch wz18;do
   if [ -x "/etc/init.d/$name" ];then "/etc/init.d/$name" stop || :;"/etc/init.d/$name" disable || :;fi
 done
 rm -f "$W" /etc/init.d/wz18 /etc/init.d/wz18-watch /etc/hotplug.d/iface/98-wz18
 for id in 18 19;do rm -f "$F/input/$id-wz18.nft" "$F/forward/$id-wz18.nft";done
 for file in tag mode preference duo game.nft reserve.nft measure snapshot watch;do rm -f "$G/$file";done
 rmdir "$G" 2>/dev/null || :
 if [ -f "$D/acct" ];then cat "$D/acct" >/proc/sys/net/netfilter/nf_conntrack_acct;fi
 rm -f "$D/router" "$D/installing" "$B/hash" /tmp/wz19.cache /tmp/wz19.live /tmp/wz19.samples
 fw4 reload
}
[ "$(id -u)" = 0 ] || fail 'Нужны права root.'
cmd=${1:-help}
case "$cmd" in
 help) echo 'Call of Duty: Warzone | plan-vps, vps, plan-router, router, plan-change, change, back, status, auto, pl, de, hy2, remove';exit;;
 status|auto|pl|de|hy2) exec "$W" "$cmd";;
esac
ep_start
case "$cmd" in
 _ep_timer) ep_restore "$2";exit;;
 change|plan-change|back) change;exit;;
 remove)
   yes 'Удалить установленную этим мастером службу GRE?' || exit 0
   if [ -f "$D/router" ];then cleanup_router
   elif [ -f "$D/vps-pl" ] || [ -f "$D/vps-de" ];then
     systemctl disable --now wz18
     rm -f /etc/systemd/system/wz18.service /usr/local/sbin/wz18 "$D/vps-pl" "$D/vps-de" "$D/vps.old" "$D/unit.old"
     systemctl daemon-reload
   else fail 'Нет установки этого мастера.';fi;exit;;
esac
mkdir "$T/src" "$T/out"
site=pl;net=208;mac=;lan=;tag=;de=off
cat >"$T/src/duo" <<'END_GRE_TEMPLATE'
#!/bin/sh
# Sourced under the main wz18 lock.
pref=$(cat preference 2>/dev/null || echo auto)
de=@DE@
init_de(){
 [ "$de" != off ] || return 0
 [ "$(ipnow)" = "$wan" ] || return 1
 for c in input forward;do
   if ! nft list chain inet fw4 "$c" | grep -q "wz19-$c";then
     nft "insert rule inet fw4 $c $(cat /usr/share/nftables.d/chain-pre/$c/19-wz18.nft)" || return 1
   fi
 done
 ip -4 route replace unreachable default metric 45000 table 18119 || return 1
 ip -4 rule |grep -q '^97:.*fwmark 0xc00000/0xc00000 lookup 18119' || ip -4 rule add pref 97 fwmark 0xc00000/0xc00000 lookup 18119 || return 1
 ip -4 rule |grep -q '^94:.*from 10.253.208.2 .*lookup 18118' || ip -4 rule add pref 94 from 10.253.208.2/32 ipproto udp dport 33434 lookup 18118 || return 1
 ip -4 rule |grep -q '^95:.*from 10.253.209.2 .*lookup 18119' || ip -4 rule add pref 95 from 10.253.209.2/32 ipproto udp dport 33434 lookup 18119 || return 1
 if [ ! -e /sys/class/net/wz18de ];then
   ip link add wz18de type gre local "$wan" remote "$de" dev @IF@ ttl 64 || return 1
 fi
 ip addr replace 10.253.209.2/30 dev wz18de || return 1
 ip link set wz18de mtu @MTU@ up || return 1
 ip -4 route replace default dev wz18de metric 10 table 18119
}
unlink_de(){
 [ "$de" != off ] || return 0
 ip -4 rule del pref 94 from 10.253.208.2/32 ipproto udp dport 33434 lookup 18118 2>/dev/null || :
 ip -4 rule del pref 95 from 10.253.209.2/32 ipproto udp dport 33434 lookup 18119 2>/dev/null || :
 ip -4 rule del pref 97 fwmark 0xc00000/0xc00000 lookup 18119 2>/dev/null || :
 ip -4 route del unreachable default metric 45000 table 18119 2>/dev/null || :
 ip link del wz18de 2>/dev/null || :
 rm -f /tmp/wz19.state /tmp/wz19.choice
}
test_de(){
 [ "$de" != off ] || return 1
 [ "$(ipnow)" = "$wan" ] &&
 ip -4 route get @PL@ from "$pc" iif @LAN@ mark 0xc00000 2>/dev/null | grep -q 'dev wz18de table 18119' &&
 ping -q -I wz18de -c 1 -W 1 -w 2 -s 24 10.253.209.1 >/dev/null 2>&1
}
load_cache(){
 [ -s /tmp/wz19.cache ] || return 0
 awk -v t="$(date +%s)" '$2>t && $3=="de" && $1~/^[0-9.]+$/ && $2-t<=43200 {printf "add element inet wz18game prefer_de { %s timeout %ds }\n",$1,$2-t}' /tmp/wz19.cache
}
choose_rules(){
 echo 'flush chain inet wz18game choose'
 case "$1" in
  auto) echo 'add rule inet wz18game choose ip daddr @de_active ct mark set ct mark | 0x00c00000 return'
        echo 'add rule inet wz18game choose ip daddr @pl_active ct mark set ct mark | 0x00400000 return'
        echo 'add rule inet wz18game choose ip daddr @prefer_de ct mark set ct mark | 0x00c00000 return'
        echo 'add rule inet wz18game choose ct mark set ct mark | 0x00400000' ;;
  de) echo 'add rule inet wz18game choose ct mark set ct mark | 0x00c00000' ;;
  *) echo 'add rule inet wz18game choose ct mark set ct mark | 0x00400000' ;;
 esac
}
select_new(){
 if [ "$(cat /tmp/wz19.choice 2>/dev/null || :)" != "$1" ];then
  choose_rules "$1" |nft -f - || return 1
  echo "$1" >/tmp/wz19.choice
 fi
}
active_traffic(){
 nft list set inet wz18game "$1_active" 2>/dev/null | grep -q 'elements ='
}
duo_health(){
 [ "$mode" = direct ] && [ ! -e /tmp/wz18.paused ] || return 0
 if [ -e /tmp/wz18.wandown ] || [ -z "$(ipnow)" ] || [ "$(cat /sys/class/net/@IF@/carrier 2>/dev/null)" = 0 ];then
   status_line 'waiting-for-WAN'
   rm -f /tmp/wz19.state
   return 0
 fi
 repair || :
 np=0; nd=0
 if [ -s /tmp/wz19.state ];then read -r np nd </tmp/wz19.state || :;fi
 test_de 8>&- & job=$!
 if test_gre;then np=0;elif [ "$np" -lt 4 ];then np=$((np+1));fi
 if wait "$job";then nd=0;elif [ "$nd" -lt 4 ];then nd=$((nd+1));fi
 echo "$np $nd" >/tmp/wz19.state
 choice=$pref
 if [ "$pref" = auto ];then
   if [ "$nd" -ge 2 ];then choice=pl
   elif [ "$np" -ge 2 ];then choice=de;fi
 fi
 select_new "$choice" || :
 status_line "GRE pl_fail=$np de_fail=$nd new=$choice"
 [ "$np" -eq 4 ] || [ "$nd" -eq 4 ] || return 0
 must=no
 case "$pref" in
   pl) if [ "$np" -eq 4 ];then must=yes;fi ;;
   de) if [ "$nd" -eq 4 ];then must=yes;fi ;;
   auto)
     if [ "$np" -eq 4 ] && [ "$nd" -eq 4 ];then must=yes
     elif [ "$np" -eq 4 ] && ! active_traffic de;then must=yes
     elif [ "$nd" -eq 4 ] && active_traffic de && ! active_traffic pl;then must=yes;fi ;;
 esac
 if [ "$must" = yes ];then
   to_hy2 automatic || status_line 'GRE fail awaiting-Podkop'
 fi
}
END_GRE_TEMPLATE
cat >"$T/src/game.nft" <<'END_GRE_TEMPLATE'
table inet wz18game {
 set bypass {
   type ipv4_addr
   flags interval
   elements = { 0.0.0.0/8, 10.0.0.0/8, 100.64.0.0/10, 127.0.0.0/8, 169.254.0.0/16, 172.16.0.0/12, @WAN@, 192.0.0.0/24, 192.0.2.0/24, 192.88.99.0/24, 192.168.0.0/16, 198.18.0.0/15, 198.51.100.0/24, 203.0.113.0/24, 224.0.0.0/3 }
 }
 set prefer_de { type ipv4_addr; flags timeout; timeout 12h; size 256; }
 set pl_active { type ipv4_addr; flags dynamic,timeout; timeout 35s; size 64; }
 set de_active { type ipv4_addr; flags dynamic,timeout; timeout 35s; size 64; }
 chain choose {
   ip daddr @prefer_de ct mark set ct mark | 0x00c00000 return
   ct mark set ct mark | 0x00400000
 }
 chain public_udp {
   ct status dnat return
   ip daddr @bypass return
   fib daddr type local return
   ct mark & 0x00c00000 == 0 ct state established ct mark set ct mark | 0x00400000
   ct mark & 0x00c00000 == 0 jump choose
   ct mark & 0x00c00000 == 0x00c00000 counter meta mark set 0x00c00000 return
   counter meta mark set 0x00400000
 }
 chain select_game {
   type filter hook prerouting priority -160; policy accept;
   iifname "@IF@" ip protocol gre ip saddr != { @PL@, @DE@ } counter drop
   iifname "wz18pl" ip saddr 10.253.208.1 ip daddr 10.253.208.2 icmp type echo-reply ct state established counter accept
   iifname "wz18pl" ip daddr 10.253.208.2 icmp type destination-unreachable ct state related counter accept
   iifname "wz18pl" ip daddr @PC@ udp dport @PORT@ ct state established counter accept
   iifname "wz18pl" ip daddr @PC@ ip protocol icmp ct state related counter accept
   iifname "wz18pl" counter drop
   iifname "wz18de" ip saddr 10.253.209.1 ip daddr 10.253.209.2 icmp type echo-reply ct state established counter accept
   iifname "wz18de" ip daddr 10.253.209.2 icmp type destination-unreachable ct state related counter accept
   iifname "wz18de" ip daddr @PC@ udp dport @PORT@ ct state established counter accept
   iifname "wz18de" ip daddr @PC@ ip protocol icmp ct state related counter accept
   iifname "wz18de" counter drop
   iifname "@LAN@" ether saddr @MAC@ ip6 daddr 2000::/3 udp sport @PORT@ counter drop
   iifname "@LAN@" ip saddr @PC@ udp sport @PORT@ ether saddr @MAC@ jump public_udp
 }
 chain after_podkop {
   type filter hook prerouting priority -120; policy accept;
   meta mark & 0x00100000 == 0x00100000 iifname "@LAN@" ip saddr @PC@ udp sport @PORT@ ether saddr @MAC@ jump public_udp
 }
 chain probe_guard {
   type filter hook output priority -5; policy accept;
   ip saddr 10.253.208.2 udp dport 33434 oifname != "wz18pl" counter drop
   ip saddr 10.253.209.2 udp dport 33434 oifname != "wz18de" counter drop
 }
 chain prevent_leak {
   type filter hook forward priority -5; policy accept;
   meta mark 0x00400000 oifname != "wz18pl" counter drop
   meta mark 0x00c00000 oifname != "wz18de" counter drop
   oifname "wz18pl" iifname "@LAN@" ip saddr @PC@ udp sport @PORT@ meta mark 0x00400000 udp dport >= 10000 ct state established ct original packets >= 25 ct reply packets >= 10 update @pl_active { ip daddr }
   oifname "wz18pl" iifname "@LAN@" ip saddr @PC@ udp sport @PORT@ meta mark 0x00400000 counter accept
   oifname "wz18pl" counter drop
   oifname "wz18de" iifname "@LAN@" ip saddr @PC@ udp sport @PORT@ meta mark 0x00c00000 udp dport >= 10000 ct state established ct original packets >= 25 ct reply packets >= 10 update @de_active { ip daddr }
   oifname "wz18de" iifname "@LAN@" ip saddr @PC@ udp sport @PORT@ meta mark 0x00c00000 counter accept
   oifname "wz18de" counter drop
 }
}
END_GRE_TEMPLATE
cat >"$T/src/measure" <<'END_GRE_TEMPLATE'
#!/bin/sh
set -eu
# dynamic-auto-v1
umask 077
cd /etc/wz18
exec 7>/var/lock/wz19-probe.lock
flock -n 7 || exit 0
[ "$(cat mode)" = direct ] || exit 0
[ ! -e /tmp/wz18.paused ] && [ ! -e /tmp/wz18.wandown ] || exit 0
[ "$(cat /tmp/wz19.state 2>/dev/null)" = "0 0" ] || exit 0
grep -qx "de=off" duo && exit 0
now=$(date +%s)
c=/tmp/wz19.cache
history=/tmp/wz19.samples
live=/tmp/wz19.live
touch "$c"
# Consider only recently active direct game traffic. Ignore stale 35s pins.
ip=$(
 { for l in pl de;do nft list set inet wz18game "$l"_active 2>/dev/null || :;done; } |
 awk 'FILENAME=="-" {
  for(i=1;i<=NF;i++) if($i~/^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$/) seen[$i]=1
  next
 }
 $3=="udp" && $5>=5 && $6=="src=@PC@" && $8=="sport=@PORT@" && substr($9,7)+0>=10000 {
  ip=substr($7,5)
  if(!(ip in seen) || ip=="@DE@" || ip=="@PL@" || ip=="@WAN@")next
  n=0;mark=0
  for(i=10;i<=NF;i++){
    if($i~/^packets=/)n+=substr($i,9)+0
    if($i~/^mark=/)mark=int(substr($i,6)/4194304)%4
  }
  if((mark==1 || mark==3) && (winner=="" || n>max)){winner=ip;max=n}
 }
 END{print winner}' - /proc/net/nf_conntrack
)
[ -n "$ip" ] || exit 0
if [ -s "$live" ];then
 read -r last previous rest <"$live" || exit 0
 if [ "$previous" = "$ip" ] && [ "$now" -ge "$last" ] && [ "$now" -lt "$((last+8))" ];then exit 0;fi
fi

tmp=$(mktemp -d /tmp/wz19run.XXXXXX)
trap 'rm -f "$tmp/pl" "$tmp/de" "$tmp/cache" "$tmp/window" "$tmp/live"; rmdir "$tmp" 2>/dev/null || :' EXIT
sample(){
 for n in 1 2 3 4 5;do
   [ -e "/sys/class/net/wz18$1" ] || break
   traceroute -4 -n -f 30 -m 30 -w 1 -q 1 -i "wz18$1" -s "10.253.$2.2" -p 33433 "$ip" 2>/dev/null |
    awk -v ip="$ip" '$1=="30" && $2==ip && $3~/^[0-9.]+$/ && $4=="ms" && NF==4 {print $3}'
   sleep .32
 done |sort -n >"$tmp/$1"
}
sample pl 208 & job=$!
sample de 209
wait "$job"
stat_rtt(){
 awk '{a[NR]=$1} END{if(NR<1){print "0 -"; exit} print NR,(a[int((NR+1)/2)]+a[int((NR+2)/2)])/2}' "$tmp/$1"
}
set -- $(stat_rtt pl) $(stat_rtt de)
exec 8>/var/lock/wz18.lock
flock -x 8
[ "$(cat mode)" = direct ] || exit 0
[ ! -e /tmp/wz18.paused ] && [ ! -e /tmp/wz18.wandown ] || exit 0
[ "$(cat /tmp/wz19.state 2>/dev/null)" = "0 0" ] || exit 0
# Cache stores a preference for FUTURE flows. No edits to conntrack or active pins.
old=$(awk -v ip="$ip" -v t="$now" '$1==ip && $2>t && $3=="de" {print "de"}' "$c")
[ "$old" = de ] || old=pl
touch "$history"
{ awk -v t="$now" -v ip="$ip" '$2==ip && $1>t-60 && $1<t {print}' "$history" | tail -n 5
  echo "$now $ip $1 $2 $3 $4"
} >"$tmp/window"
stats=$(awk '
function median(a,n, i,j,x){
 for(i=2;i<=n;i++){
  x=a[i];j=i-1
  while(j>0 && a[j]>x){a[j+1]=a[j];j--}
  a[j+1]=x
 }
 return (a[int((n+1)/2)]+a[int((n+2)/2)])/2
}
BEGIN{winp=wind=valid=0}
$3>=4 && $5>=4 && $4!="-" && $6!="-" {
 valid++
 p[valid]=$4+0; d[valid]=$6+0
 rp+=$3;rd+=$5
 if($6-$4>=1.999999)winp++
 if($4-$6>=1.999999)wind++
}
END{
 a=b="-";decision="hold"
 if(valid){
   a=median(p,valid);b=median(d,valid)
   if(NR==6 && valid>=4){
     if(winp>=4 && b-a>=1.999999 && rp>=rd)decision="pl"
     if(wind>=4 && a-b>=1.999999 && rd>=rp)decision="de"
   }
 }
 print NR,valid,a,b,winp,wind,decision
}

' "$tmp/window")
if [ "$(cat preference)" != auto ];then echo "$now $ip $1 $2 $3 $4 $stats $(cat preference)" >"$live";exit 0;fi
vote=$(echo "$stats" | awk '{print $7}')
choice=$old
case "$vote" in pl|de) choice=$vote;; esac
# Keep the last recommendation after an idle period, but always remeasure during play.
if [ "$1" -ge 4 ] && [ "$3" -ge 4 ] || [ "$choice" != "$old" ];then
 awk -v t="$now" -v i="$ip" '$1!=i && $2>t {print}' "$c" |tail -n 127 >"$tmp/cache"
 echo "$ip $((now+43200)) $choice pl=$2($1/5) de=$4($3/5)" >>"$tmp/cache"
 # A single atomic batch rebuilds just the future-address set.
 if [ "$choice" = de ] || [ "$choice" != "$old" ];then
  {
   echo 'flush set inet wz18game prefer_de'
   awk -v t="$now" '$2>t && $3=="de" && $1~/^[0-9.]+$/ && $2-t<=43200 {printf "add element inet wz18game prefer_de { %s timeout %ds }\n",$1,$2-t}' "$tmp/cache"
  } |nft -f - || exit 1
 fi
 mv "$tmp/cache" "$c"
fi
mv "$tmp/window" "$history"
echo "$now $ip $1 $2 $3 $4 $stats $choice" >"$tmp/live"
mv "$tmp/live" "$live"
if [ "$old" != "$choice" ];then
 logger -t wz18 "Auto $ip: next $old -> $choice, rolling stats $stats"
fi
END_GRE_TEMPLATE
cat >"$T/src/reserve.nft" <<'END_GRE_TEMPLATE'
table inet wz18game {
 set bypass {
   type ipv4_addr
   flags interval
   elements = { 0.0.0.0/8, 10.0.0.0/8, 100.64.0.0/10, 127.0.0.0/8, 169.254.0.0/16, 172.16.0.0/12, @WAN@, 192.0.0.0/24, 192.0.2.0/24, 192.88.99.0/24, 192.168.0.0/16, 198.18.0.0/15, 198.51.100.0/24, 203.0.113.0/24, 224.0.0.0/3 }
 }
 chain prevent_leak {
   type filter hook forward priority -5; policy accept;
   iifname != "@LAN@" return
   ether saddr != @MAC@ return
   ip6 daddr 2000::/3 udp sport @PORT@ counter drop
   ct status dnat return
   ip saddr @PC@ udp sport @PORT@ ip daddr != @bypass counter drop
   ip saddr @PC@ udp sport @PORT@ ip daddr 198.18.0.0/15 counter drop
 }
}
END_GRE_TEMPLATE
cat >"$T/src/vps" <<'END_GRE_TEMPLATE'
#!/bin/sh
set -eu
dev=wz18@SITE@
outer=47
wan=@WAN@
pl=@PL@
pc=@PC@
base=/run/wz18-@SITE@
rules(){
  mode=$1
  shift
  if [ "$mode" = up ]; then
    iptables -w 5 -C "$@" 2>/dev/null || iptables -w 5 -I "$@"
  else
    iptables -w 5 -D "$@" 2>/dev/null || :
  fi
}
filters(){
  rules "$1" FORWARD -i "$dev" -o @IF@ -s 10.253.@NET@.2 -p udp --dport 33434 -m conntrack --ctstate NEW,ESTABLISHED -m comment --comment wz19-rtt-out -j ACCEPT
  rules "$1" FORWARD -i @IF@ -o "$dev" -d 10.253.@NET@.2 -p icmp --icmp-type destination-unreachable -m conntrack --ctstate RELATED -m comment --comment wz19-rtt-back -j ACCEPT
  rules "$1" INPUT -i "$dev" -s 10.253.@NET@.2 -d 10.253.@NET@.1 -p icmp --icmp-type echo-request -j ACCEPT
  rules "$1" INPUT -i @IF@ -p "$outer" -s "$wan" -d "$pl" -m comment --comment wz18-outer -j ACCEPT
  rules "$1" FORWARD -i "$dev" -o @IF@ -s "$pc" -p udp --sport @PORT@ -m conntrack --ctstate NEW,ESTABLISHED -m comment --comment wz18-out -j ACCEPT
  rules "$1" FORWARD -i @IF@ -o "$dev" -d "$pc" -m conntrack --ctstate ESTABLISHED,RELATED -m comment --comment wz18-back -j ACCEPT
}
stop(){
  ip link del "$dev" 2>/dev/null || :
  filters down
  nft delete table inet wz18@SITE@ 2>/dev/null || :
  if [ -f "$base/forward" ]; then
    cat "$base/forward" > /proc/sys/net/ipv4/conf/@IF@/forwarding
    rm -f "$base/forward"
  fi
  rmdir "$base" 2>/dev/null || :
}
case "${1:-}" in
 stop) stop; exit 0;;
 start) ;;
 *) exit 2;;
esac
test ! -e /sys/class/net/$dev
install -d -m 700 "$base"
test -e "$base/forward" || cat /proc/sys/net/ipv4/conf/@IF@/forwarding > "$base/forward"
trap 'stop' EXIT
nft -f - <<EOF
table inet wz18@SITE@ {
 chain guard {
  type filter hook prerouting priority -305; policy accept;
  iifname "$dev" ip saddr 10.253.@NET@.2 ip daddr != { 0.0.0.0/8, 10.0.0.0/8, 100.64.0.0/10, 127.0.0.0/8, 169.254.0.0/16, 172.16.0.0/12, 192.0.0.0/24, 192.0.2.0/24, 192.168.0.0/16, 198.18.0.0/15, 198.51.100.0/24, 203.0.113.0/24, 224.0.0.0/3, $wan, 192.88.99.0/24, $pl } udp dport 33434 ip length 46 limit rate 4/second burst 6 packets counter accept comment "wz19-rtt"
  iifname "@IF@" ip daddr $pl ip protocol $outer ip saddr != $wan counter drop
  iifname "$dev" ip saddr 10.253.@NET@.2 ip daddr 10.253.@NET@.1 icmp type echo-request limit rate 3/second burst 6 packets counter accept comment "wz18-probe"
  iifname "$dev" ip saddr != $pc counter drop
  iifname "$dev" ip daddr { 0.0.0.0/8, 10.0.0.0/8, 100.64.0.0/10, 127.0.0.0/8, 169.254.0.0/16, 172.16.0.0/12, 192.0.0.0/24, 192.0.2.0/24, 192.168.0.0/16, 198.18.0.0/15, 198.51.100.0/24, 203.0.113.0/24, 224.0.0.0/3, $wan } counter drop
  iifname "$dev" udp sport @PORT@ counter accept
  iifname "$dev" counter drop
 }
 chain local {
  type filter hook input priority -10; policy accept;
  iifname "$dev" ip saddr 10.253.@NET@.2 ip daddr 10.253.@NET@.1 icmp type echo-request limit rate 3/second burst 6 packets counter accept comment "wz18-probe"
  iifname "$dev" counter drop
 }
 chain transit {
  type filter hook forward priority -10; policy accept;
  iifname "@IF@" oifname "$dev" ip daddr 10.253.@NET@.2 icmp type destination-unreachable ct state related counter accept comment "wz19-rtt"
  iifname "$dev" oifname "@IF@" ip saddr 10.253.@NET@.2 udp dport 33434 ip length 46 ct state { new, established } counter accept comment "wz19-rtt"
  iifname "$dev" oifname "@IF@" ip saddr $pc udp sport @PORT@ ct state { new, established } counter accept
  iifname "$dev" counter drop
  oifname "$dev" iifname "@IF@" ip daddr $pc ct state { established, related } counter accept
  oifname "$dev" counter drop
 }
 chain egress {
  type nat hook postrouting priority srcnat; policy accept;
  iifname "$dev" oifname "@IF@" ip saddr 10.253.@NET@.2 udp dport 33434 counter snat ip to $pl comment "wz19-rtt"
  iifname "$dev" oifname "@IF@" ip saddr $pc udp sport @PORT@ counter snat ip to $pl
 }
}
EOF
ip link add "$dev" type gre local "$pl" remote "$wan" dev @IF@ ttl 64
ip addr add 10.253.@NET@.1/30 dev "$dev"
ip link set "$dev" mtu @MTU@ up
ip route add "$pc"/32 dev "$dev"
filters up
echo 1 > /proc/sys/net/ipv4/conf/$dev/forwarding
echo 1 > /proc/sys/net/ipv4/conf/@IF@/forwarding
trap - EXIT
END_GRE_TEMPLATE
cat >"$T/src/watch" <<'END_GRE_TEMPLATE'
#!/bin/sh
cd /etc/wz18 || exit 1
# Monotonic time, in hundredths of a second. Keep health checks independent.
ticks(){
 read -r up rest </proc/uptime
 now=$((${up%.*}*100 + 1${up#*.} - 100))
}
ticks
check=$now
measure=$now
while :;do
 ticks
 if [ "$now" -ge "$check" ];then
   if read -r mode < mode && [ "$mode" = direct ];then
     /usr/sbin/wz18 check
   fi
   ticks
   check=$((now+200))
 fi
 if [ "$now" -ge "$measure" ];then
   if read -r mode < mode && [ "$mode" = direct ] && read -r pref < preference;then
     /etc/wz18/measure </dev/null &
   fi
   measure=$((measure+1000))
   [ "$measure" -gt "$now" ] || measure=$((now+1000))
 fi
 next=$check
 [ "$measure" -ge "$next" ] || next=$measure
 delay=$((next-now))
 [ "$delay" -gt 0 ] || continue
 sleep "$(printf '%d.%02d' $((delay/100)) $((delay%100)))"
done
END_GRE_TEMPLATE
cat >"$T/src/wz18" <<'END_GRE_TEMPLATE'
#!/bin/sh
set -eu
cd /etc/wz18
exec 8>/var/lock/wz18.lock
flock -x 8
wan=@WAN@
pl=@PL@
pc=@PC@
dev=wz18pl
mode=$(cat mode)
ipnow(){ ip -4 -o addr show dev @IF@ | awk 'NR==1 {split($4,a,"/");print a[1]}'; }
fw(){
 for c in input forward;do
   if ! nft list chain inet fw4 "$c" | grep -q "wz18-$c";then
     nft "insert rule inet fw4 $c $(cat /usr/share/nftables.d/chain-pre/$c/18-wz18.nft)"
   fi
 done
}
umask 077
health=/tmp/wz18.health
. ./duo
ready(){
 pidof sing-box >/dev/null &&
 nft list chain inet PodkopTable mangle 2>/dev/null |grep -q 'jump pp_ports' &&
 nft list chain inet PodkopTable pp_ports 2>/dev/null |grep -Fq 'ip saddr @PC@ udp sport @PORT@ ' &&
 nft list chain inet PodkopTable proxy 2>/dev/null |grep -q 'udp tproxy ip' &&
 jq -e --arg pl "$pl" 'any(.outbounds[]; .tag=="@TAG@-out" and .type=="hysteria2" and .server==$pl) and any(.route.rules[]; .outbound=="@TAG@-out" and .source_ip_cidr=="@PC@" and .source_port==@PORT@ and .network=="udp")' "$(uci -q get podkop.settings.config_path || echo /etc/sing-box/config.json)" >/dev/null
}
record(){
 [ "$mode" = "$1" ] && return 0
 echo "$1" >mode.tmp
 mv mode.tmp mode
 mode=$1
}
install_rules(){
 # Replace only our table and one early return. Never rewrite generated Podkop rules.
 target="$1"
 oldrules=$(nft -a list chain inet PodkopTable mangle 2>/dev/null || :)
 {
  if nft list table inet wz18game >/dev/null 2>&1;then echo 'delete table inet wz18game';fi
  case "$target" in
    direct) cat game.nft; echo; load_cache; choose_rules "$pref" ;;
    hy2) cat reserve.nft ;;
  esac
  echo
  echo "$oldrules" | awk '/comment "wz18-bypass"/ && /# handle [0-9]+$/ {print "delete rule inet PodkopTable mangle handle " $NF}'
  if [ "$target" = direct ] && [ -n "$oldrules" ];then
    echo 'insert rule inet PodkopTable mangle meta mark & 0x00400000 == 0x00400000 counter return comment "wz18-bypass"'
  fi
 } | nft -f - || return 1
 rm -f /tmp/wz19.choice
}
repair(){
 if ! nft list chain inet wz18game public_udp >/dev/null 2>&1;then
   install_rules direct || return 1
 fi
 list=$(nft list chain inet PodkopTable mangle 2>/dev/null || :)
 if [ -n "$list" ];then
   case "$list" in
    *wz18-bypass*) : ;;
    *) nft 'insert rule inet PodkopTable mangle meta mark & 0x00400000 == 0x00400000 counter return comment "wz18-bypass"' || : ;;
   esac
 fi
}
unlink_gre(){
 unlink_de
 ip -4 rule del pref 98 fwmark 0x400000/0x400000 lookup 18118 2>/dev/null || :
 ip -4 route del unreachable default metric 45000 table 18118 2>/dev/null || :
 ip link del "$dev" 2>/dev/null || :
}
link_gre(){
 [ "$(ipnow)" = "$wan" ] || return 1
 fw || return 1
 ip -4 route replace unreachable default metric 45000 table 18118 || return 1
 ip -4 rule |grep -q '^98:.*fwmark 0x400000/0x400000 lookup 18118' || ip -4 rule add pref 98 fwmark 0x400000/0x400000 lookup 18118 || return 1
 if [ ! -e /sys/class/net/$dev ];then
   ip link add "$dev" type gre local "$wan" remote "$pl" dev @IF@ ttl 64 || return 1
 fi
 ip addr replace 10.253.208.2/30 dev "$dev" || return 1
 ip link set "$dev" mtu @MTU@ up || return 1
 ip -4 route replace default dev "$dev" metric 10 table 18118 || return 1
 init_de || { logger -t wz18 "German GRE unavailable"; [ "$pref" != de ]; }
}
test_gre(){
 [ "$(ipnow)" = "$wan" ] &&
 ip -4 route get @DE@ from "$pc" iif @LAN@ mark 0x400000 2>/dev/null |grep -q 'dev wz18pl table 18118' &&
 ping -q -I "$dev" -c 1 -W 1 -w 2 -s 24 10.253.208.1 >/dev/null 2>&1
}
status_line(){
 echo "$*" > "$health"
}
to_hy2(){
 if ! ready;then
  status_line "GRE unavailable or HY2 requested. Waiting for Podkop/sing-box readiness."
  return 1
 fi
 install_rules hy2 || return 1
 record hy2
 unlink_gre
 status_line "HY2 $1"
 echo "$(date '+%Y-%m-%d %H:%M:%S') HY2 $1" >/tmp/wz18.last
 logger -t wz18 "UDP @PORT@ switched to Podkop/Hysteria2 ($1)"
}
queues(){ :; }
case "${1:-status}" in
  up) rm -f /tmp/wz19.state /tmp/wz18.paused /tmp/wz18.wandown
      if [ "$mode" = direct ];then
        install_rules direct
        status_line "GRE starting"
        link_gre || logger -t wz18 "GRE not available. Waiting for WAN or backup."
      else
        install_rules hy2
        status_line "HY2 selected"
      fi
      queues ;;
  down) touch /tmp/wz18.wandown
        if [ "$mode" = direct ];then ip link del wz18de 2>/dev/null || :; ip link del "$dev" 2>/dev/null || :;fi
        status_line 'waiting-for-WAN'
        : ;;
  direct|auto|pl|de)
      pref=$1
      if [ "$pref" = de ] && [ "$de" = off ];then echo "DE отключён";exit 1;fi
      if [ "$pref" = direct ];then pref=auto;fi
      if ! link_gre;then
        [ "$mode" != hy2 ] || unlink_gre
        echo 'GRE initialization failed. Check WAN IP.' >&2
        exit 1
      fi
      validate=test_gre
      if [ "$pref" = de ];then validate=test_de;fi
      if ! "$validate" && ! "$validate";then
        [ "$mode" != hy2 ] || unlink_gre
        echo 'GRE probe failed. Mode unchanged.' >&2
        exit 1
      fi
      install_rules direct
      if [ "$(cat preference 2>/dev/null || :)" != "$pref" ];then
        echo "$pref" >preference.tmp; mv preference.tmp preference
      fi
      record direct
      rm -f /tmp/wz18.paused /tmp/wz18.wandown /tmp/wz19.state
      status_line 'GRE starting'
      logger -t wz18 "UDP @PORT@ switched to GRE ($pref)" ;;
  hy2) to_hy2 manual ;;
  check) duo_health ;;
  ready) ready ;;
  stop) touch /tmp/wz18.paused; install_rules stop; unlink_gre; : ;;
  status) echo "mode=$mode preference=$pref wan=$(ipnow) Poland=$pl Germany=$de"
          if [ -e "$health" ];then echo "health=$(cat "$health")";fi
          if [ -e /tmp/wz18.last ];then echo "last_backup=$(cat /tmp/wz18.last)";fi
          if ready;then echo 'HY2 configuration and listener OK';else echo 'HY2 local check failed';fi
          nft list chain inet PodkopTable mangle 2>/dev/null |grep -E 'wz18-bypass|@PORT@ meta mark' || :
          if [ "$mode" = direct ];then
            for exitname in pl de;do
              nft list set inet wz18game "${exitname}_active" 2>/dev/null | awk -v e="$exitname" '{for(i=1;i<=NF;i++)if($i~/^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$/) print "recent game", $i, "via",e}'
            done
          fi
          if [ -s /tmp/wz19.cache ];then
             echo "Next connection: IP, expiry (epoch), choice, median RTT in ms and replies"
             awk -v t="$(date +%s)" '$2>t' /tmp/wz19.cache
          fi
          ip -s link show wz18de 2>/dev/null || :
          ip -s link show "$dev" 2>/dev/null || :
          ip -4 rule show |grep -E '^(94|95|97|98|105):' || :
          nft list table inet wz18game 2>/dev/null || :
          true
          true 2>/dev/null || : ;;
  *) echo 'wz18 auto | pl | de | hy2 | status'; exit 2 ;;
esac
END_GRE_TEMPLATE
cat >"$T/src/wz18-watch" <<'END_GRE_TEMPLATE'
#!/bin/sh /etc/rc.common
START=99
STOP=11
USE_PROCD=1
start_service(){
 procd_open_instance
 procd_set_param command /etc/wz18/watch
 procd_set_param respawn 3600 5 5
 procd_set_param stderr 1
 procd_close_instance
}
END_GRE_TEMPLATE
cat >"$T/src/snapshot" <<'END_GRE_TEMPLATE'
#!/bin/sh
set -eu
cd /etc/wz18
mode=$(cat mode)
echo "vps $(sed -n 's/^pl=//p' /usr/sbin/wz18) $(sed -n 's/^de=//p' duo)"
echo "mode=$mode preference=$(cat preference)"
if [ -r /tmp/wz18.health ];then echo "health=$(cat /tmp/wz18.health)"; fi
if [ -r /tmp/wz19.cache ];then
 awk -v t="$(date +%s)" '$2>t {print "cache",$0,t}' /tmp/wz19.cache
fi

# Two snapshots: count traffic during this interval, not since launch.
snap(){
 awk '$3=="udp" && $6=="src=@PC@" && $8=="sport=@PORT@" && $5>=5 {
   ip=substr($7,5); port=substr($9,7)+0
   if(port<10000 || port>65535 || ip!~/^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$/)next
   split(ip,a,".")
   if(a[1]==0 || a[1]==10 || a[1]==127 || a[1]>=224 ||
      (a[1]==100 && a[2]>=64 && a[2]<=127) || (a[1]==169 && a[2]==254) ||
      (a[1]==172 && a[2]>=16 && a[2]<=31) || (a[1]==192 && a[2]==168) ||
      (a[1]==198 && (a[2]==18 || a[2]==19)))next
   cnt=0; m=0
   for(i=10;i<=NF;i++){
     if($i~/^packets=/)p[++cnt]=substr($i,9)+0
     if($i~/^mark=/)m=substr($i,6)+0
   }
   if(cnt==2)print ip,port,p[1],p[2],int(m/4194304)%4
 }' /proc/net/nf_conntrack
}
winner=$(
 { snap; echo SECOND; sleep 2; snap; } |
 awk '$1=="SECOND"{after=1;next}
 {key=$1":"$2
  if(!after){out[key]=$3;inc[key]=$4;next}
  x=$3-out[key];y=$4-inc[key]
  if(x<0)x=$3
  if(y<0)y=$4
  if(x<12 || y<6 || x+y<30)next
  if(x+y>best){best=x+y;result=$1" "$2" "$5" "x" "y}
 } END{if(best)print result}'
)
[ -n "$winner" ] || exit 0
set -- $winner
ip=$1
port=$2
path=unknown
if [ "$mode" = direct ];then
 case "$3" in
  1) mark=0x400000;peer=pl ;;
  3) mark=0xc00000;peer=de ;;
  *) mark=0;peer=none ;;
 esac
 if [ "$peer" != none ] && ip -4 route get "$ip" from @PC@ iif @LAN@ mark "$mark" 2>/dev/null | grep -q "dev wz18$peer ";then
    path=$peer
 fi
elif [ "$mode" = hy2 ] && /usr/sbin/wz18 ready >/dev/null 2>&1;then
 path=hy2
fi
echo "game $ip $port $path $4 $5"
if [ -r /tmp/wz19.live ];then
 awk -v t="$(date +%s)" -v ip="$ip" '$2==ip && t-$1<30 && t>=$1 {print "rtt",$4,$6,$NF,$3,$5}' /tmp/wz19.live
fi
END_GRE_TEMPLATE
cat >"$T/src/wz18.service" <<'END_GRE_TEMPLATE'
[Unit]
Description=Call of Duty Warzone GRE @SITE@
After=network-online.target ufw.service
Wants=network-online.target
[Service]
Type=oneshot
RemainAfterExit=yes
ExecStart=/usr/local/sbin/wz18 start
ExecStop=/usr/local/sbin/wz18 stop
Restart=on-failure
RestartSec=15
[Install]
WantedBy=multi-user.target
END_GRE_TEMPLATE
cat >"$T/src/hotplug" <<'END_GRE_TEMPLATE'
#!/bin/sh
[ "$INTERFACE" = wan ] || exit 0
case "$ACTION" in
 ifup) /usr/sbin/wz18 up ;;
 ifupdate) [ "${IFUPDATE_ADDRESSES:-0}" != 1 ] || /usr/sbin/wz18 up ;;
 ifdown) /usr/sbin/wz18 down ;;
esac
END_GRE_TEMPLATE
cat >"$T/src/init" <<'END_GRE_TEMPLATE'
#!/bin/sh /etc/rc.common
START=98
STOP=12
start() { echo 1 >/proc/sys/net/netfilter/nf_conntrack_acct; /usr/sbin/wz18 up; }
stop() { /usr/sbin/wz18 stop; }
END_GRE_TEMPLATE
cat >"$T/src/18-in.nft" <<'END_GRE_TEMPLATE'
iifname "@IF@" ip saddr @PL@ ip daddr @WAN@ ip protocol 47 counter accept comment "wz18-input"
END_GRE_TEMPLATE
cat >"$T/src/18-fw.nft" <<'END_GRE_TEMPLATE'
iifname "@LAN@" oifname "wz18pl" ether saddr @MAC@ ip saddr @PC@ udp sport @PORT@ meta mark 0x00400000 counter accept comment "wz18-forward"
END_GRE_TEMPLATE
cat >"$T/src/19-in.nft" <<'END_GRE_TEMPLATE'
iifname "@IF@" ip saddr @DE@ ip daddr @WAN@ ip protocol 47 counter accept comment "wz19-input"
END_GRE_TEMPLATE
cat >"$T/src/19-fw.nft" <<'END_GRE_TEMPLATE'
iifname "@LAN@" oifname "wz18de" ether saddr @MAC@ ip saddr @PC@ udp sport @PORT@ meta mark 0x00c00000 counter accept comment "wz19-forward"
END_GRE_TEMPLATE

case "$cmd" in
 router|plan-router) router;;
 vps|plan-vps) vps;;
 *) fail 'Выполните help.';;
esac

