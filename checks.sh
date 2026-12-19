#!/bin/sh
set -eu
umask 077
export PATH=/usr/sbin:/usr/bin:/sbin:/bin
die(){ echo "$*" >&2;exit 1; }
d=/etc/warzone-gre
p=/etc/podkop-ports
grecheck(){
 if [ ! -d /sys/module/ip_gre ] && [ ! -e /sys/class/net/gre0 ];then
  if ! find "/lib/modules/$(uname -r)" -name 'ip_gre.ko*' 2>/dev/null | grep -q .;then
   die 'Не удалось подтвердить поддержку GRE. Проверьте модуль ip_gre.'
  fi
 fi
}
case "$1" in
 detect)
  dev=$(ip -4 route show default|awk 'NR==1{for(i=1;i<NF;i++)if($i=="dev")print $(i+1)}')
  [ -n "$dev" ] || die 'Не найден интерфейс по умолчанию.'
  wan=$(ip -4 -o addr show dev "$dev"|awk 'NR==1{split($4,a,"/");print a[1]}')
  echo "WAN $dev $wan $(cat /sys/class/net/"$dev"/mtu)"
  if [ "$2" = router ];then
   lan=$(ip -4 route get "$3"|awk 'NR==1{for(i=1;i<NF;i++)if($i=="dev")print $(i+1)}')
   echo "LAN $lan"
  fi;;
 probe)
  [ -r /etc/openwrt_release ] || die 'Нужен OpenWrt.'
  [ ! -e "$p/draft" ] && [ ! -e "$p/armed" ] && [ ! -e "$p/rolling" ] || die 'Сначала завершите работу с черновиком Podkop.'
  if [ ! -e "$p/pp" ] && [ -s "$p/rules" ];then die "Есть старые правила Podkop Ports. Проверьте конфигурацию.";fi
  if [ -e "$p/pp" ];then [ -x "$p/pp" ] && [ -x /usr/bin/podkop-ports ] || die 'Проверьте установку Podkop Ports.';echo PP_PRESENT;fi
  if grep -Fqx "$2 udp src $3 $4" "$p/rules" 2>/dev/null;then echo RULE_PRESENT;fi
  if [ "$5" != off ];then
   grecheck
   for t in fw4 jq nft ip traceroute ping sing-box flock uci;do command -v "$t" >/dev/null || die "Отсутствует $t";done
   [ -r /proc/net/nf_conntrack ] || die 'Нет conntrack.'
   [ ! -e /usr/sbin/wz18 ] && [ ! -e /etc/wz18 ] && [ ! -e "$d/router" ] || die 'GRE уже установлен. Откройте обслуживание.'
   cfg=$(uci -q get podkop.settings.config_path || echo /etc/sing-box/config.json)
   jq -e --arg k "$4-out" --arg s "$5" 'any(.outbounds[]; .tag==$k and .type=="hysteria2" and .server==$s)' "$cfg" >/dev/null || die 'Нужна секция Hysteria 2 с IP первого VPS.'
   ip -4 -o addr show dev "$6" |awk -v a="$7" 'NR==1{split($4,b,"/");if(b[1]==a)ok=1} END{exit !ok}' || die 'Проверьте WAN и его адрес.'
   [ -d "/sys/class/net/$8" ] || die 'Проверьте LAN.'
   [ "$9" -le "$(($(cat /sys/class/net/"$6"/mtu)-24))" ] || die 'Слишком большой MTU.'
  fi;;
 vps)
  grecheck
  [ ! -e /usr/local/sbin/wz18 ] && [ ! -e /etc/systemd/system/wz18.service ] && [ ! -e "$d/vps-pl" ] && [ ! -e "$d/vps-de" ] || die 'VPS уже настроен. Автоматическая переустановка отключена.';;
 backup)
  b=$(mktemp -d /etc/wz-backup.XXXXXX)
  cp -p /usr/bin/podkop "$b/generator"
  for f in rules pp;do if [ -f "$p/$f" ];then cp -p "$p/$f" "$b/$f";fi;done
  echo "Копия Podkop Ports на роутере: $b";;
 snapshot) exec /etc/wz18/snapshot;;
 managed)
  case "$2" in
   router) [ -f "$d/router" ] && grep -Fqx "pl=$3" /usr/sbin/wz18 && grep -Fqx "de=$4" /etc/wz18/duo || die 'Профиль не соответствует GRE на роутере.';;
   pl|de) [ -f "$d/vps-$2" ] && grep -Fqx "pl=$3" /usr/local/sbin/wz18 || die 'Роль VPS или адрес не совпадает.';;
   rule) [ ! -e "$d/router" ] || die 'Сначала удалите GRE.'
    [ ! -e "$p/draft" ] && [ -f "$p/rules" ] || die 'Нет правил или есть черновик.'
    awk -v r="$3 udp src $4 $5" '$0==r{print "ROW "NR;ok++}END{exit ok!=1}' "$p/rules" || die 'Не найдено точное правило этого профиля.';;
  esac;;
 *) exit 2;;
esac
