## Запуск

Из корня репозитория запустить проект и открыть `http://127.0.0.1:5184`.

```bash
dotnet run --project HW-4/AuthDemo.csproj
```

Профиль запуска включает `Development` и слушает только локальный адрес. В этом режиме доступны учебные аккаунты.

| Логин | Пароль | Роли |
| --- | --- | --- |
| `alice` | `p@ss` | `user`, `admin` |
| `bob` | `p@ss` | `user` |

## Вход через Cookie

Форма `/login` принимает логин и пароль. После входа откроется `/profile`. Ссылка «Раздел администратора» ведёт на `/admin`, доступный `alice`. Вход и выход защищены antiforgery-токенами. При выходе сервер отзывает сессию.

## Вход в API через JWT Bearer

Получите пару токенов. Команды ниже используют `curl` и `jq`.

```bash
base=http://127.0.0.1:5184
tokens=$(curl -fsS "$base/api/token" \
  -H 'Content-Type: application/json' \
  -d '{"username":"alice","password":"p@ss"}')
access=$(jq -r '.access_token' <<< "$tokens")
refresh=$(jq -r '.refresh_token' <<< "$tokens")

curl -fsS "$base/api/me" -H "Authorization: Bearer $access"
curl -fsS "$base/api/admin" -H "Authorization: Bearer $access"
```

Получите новую пару через `/api/token/refresh`. Каждый refresh-токен можно использовать один раз.

```bash
curl -fsS "$base/api/token/refresh" \
  -H 'Content-Type: application/json' \
  -d "$(jq -nc --arg token "$refresh" '{refreshToken: $token}')"
```

Access-токен действует 15 минут. Сессии и хеши refresh-токенов хранятся в памяти. При перезапуске приложения создаётся новый ключ подписи, и выданные ранее токены и сессии перестают действовать