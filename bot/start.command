#!/bin/zsh
cd "${0:A:h}/.." || exit 1
if [[ -z "$BOT_TOKEN" ]]; then
 read -rs 'BOT_TOKEN?Токен Telegram (ввод скрыт): '
 echo
 export BOT_TOKEN
fi
exec node bot/local.mjs
