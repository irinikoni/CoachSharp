#!/bin/bash
# Runs inside a virtual display the size of the app window: smoke test, then one screenshot per tab.
set -x
out=ci/out
app=/tmp/app/CoachSharp

timeout 60 "$app" --smoke
echo "smoke exit $?"

"$app" &
pid=$!
sleep 10

shot() { import -window root "$out/$1.png"; }
click() { xdotool mousemove "$1" "$2" click 1; sleep 3; }

# Plays one made-up round into the app the way CS2 does
feed() {
  curl -sS -m 5 http://127.0.0.1:30078/ -d "{\"auth\":{\"token\":\"cisampletoken\"},\"provider\":{\"steamid\":\"76561198000000001\"},\"map\":{\"name\":\"de_mirage\",\"phase\":\"live\",\"round\":$1,\"team_ct\":{\"consecutive_round_losses\":1}},\"round\":{$2},\"player\":{\"steamid\":\"76561198000000001\",\"team\":\"CT\",\"state\":{$3},\"weapons\":{\"weapon_0\":{\"name\":\"weapon_usp_silencer\",\"type\":\"Pistol\",\"state\":\"active\"}}}}"
  echo
  sleep 1
}
feed 3 '"phase":"freezetime"' '"health":100,"armor":100,"helmet":true,"money":2900,"equip_value":1200,"round_kills":0,"round_totaldmg":0'
feed 3 '"phase":"live"' '"health":100,"armor":100,"helmet":true,"money":2900,"equip_value":1200,"round_kills":1,"round_totaldmg":112'
feed 3 '"phase":"live"' '"health":0,"armor":0,"helmet":false,"money":2900,"equip_value":0,"round_kills":1,"round_totaldmg":112'
feed 3 '"phase":"over","win_team":"T"' '"health":0,"armor":0,"helmet":false,"money":4600,"equip_value":0,"round_kills":1,"round_totaldmg":112'
feed 4 '"phase":"freezetime"' '"health":100,"armor":0,"helmet":false,"money":4600,"equip_value":200,"round_kills":0,"round_totaldmg":0'

shot 1-home
click 235 17
shot 2-mechanics
click 313 17
shot 3-tactics
click 376 17
shot 4-maps
click 424 17
shot 5-live

kill -0 $pid && echo "app still running"
kill $pid
