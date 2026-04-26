#!/bin/bash
set -euo pipefail

#platformio run --target upload

PORT=/dev/ttyUSB0
TIO=tio


send_line() {
  echo $1
  echo "$1" | tio $PORT --script "expect('SETTINGS: Written:', 1000)"

}

configure() {
  local network=$1
  local meta=$2
  local metaLine=$3

  send_line reset
  
  while read line; do
    send_line "$line"
  done <"$network"

  send_line "`sed "${metaLine}q;d" "$meta"`"
  
  send_line reboot
}

configure "networks/uurt_x1" "metas/8r" $1
