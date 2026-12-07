# Запросы через `fetch` и их отмена

## 1. Как получить данные

`fetch` отправляет HTTP-запрос и возвращает промис. Когда приходит ответ сервера, браузер отдаёт объект `Response`. Даже ответы `404` и `500` приходят обычным способом, поэтому статус проверяют через `response.ok`. Это свойство равно `true` для кодов от `200` до `299`.

```javascript
async function loadJson(url, signal) {
  const response = await fetch(url, { signal });
  if (!response.ok) throw new Error(`HTTP ${response.status}`);
  return response.json();
}
```

Тело ответа можно прочитать один раз. Для разных форматов есть `json()`, `text()` и `blob()`.

### Состояния запроса на странице

Удобно хранить одно поле `status`. По нему интерфейс решает, что показать.

| Статус | Что происходит |
| --- | --- |
| `idle` | Запрос ещё не отправляли. |
| `loading` | Ждём ответ. |
| `success` | Данные готовы. |
| `error` | Запрос завершился ошибкой. |
| `aborted` | Запрос отменили. Обычно сообщение об ошибке не нужно. |

## 2. Отмена и тайм-аут

`AbortController` создаёт сигнал отмены. Его передают в `fetch`, а когда запрос теряет актуальность, вызывают `controller.abort()`. Например, этот вызов можно привязать к кнопке «Отмена». При обычной отмене промис отклоняется с ошибкой `AbortError`. Отменённый сигнал остаётся в этом состоянии, поэтому для следующего запроса создают новый контроллер.

`AbortSignal.timeout(5000)` отменяет операцию по тайм-ауту и обычно даёт ошибку `TimeoutError`. `AbortSignal.any()` объединяет несколько сигналов. Например, запрос завершится при ручной отмене или по истечении времени.

```javascript
const controller = new AbortController();
const signal = AbortSignal.any([
  controller.signal,
  AbortSignal.timeout(5000),
]);

// Вызов controller.abort() отменит этот запрос.
const users = await loadJson('/api/users', signal);
```

Поддержку этих методов нужно учитывать в целевых браузерах. Тайм-аут также можно задать обычным `setTimeout`, который вызовет `abort()`. Таймер при этом очищают после завершения запроса.

## 3. Как избежать гонки запросов

При быстром вводе в поиск браузер может отправить запросы для `a`, `ab` и `abc`. Если ответ для `a` придёт последним, он может затереть результаты для `abc`. Это пример гонки запросов.

Используют два приёма. `AbortController` отменяет предыдущий запрос. Порядковый номер помогает проверить, что данные или ошибка относятся к последнему запуску, даже если предыдущая операция уже успела получить ответ. Индикатор загрузки тоже сбрасывает только актуальный запрос.

```javascript
let activeController;
let lastRequestId = 0;

async function search(query) {
  activeController?.abort();

  const controller = new AbortController();
  activeController = controller;
  const requestId = ++lastRequestId;
  setLoading(true);

  try {
    const url = `/api/search?q=${encodeURIComponent(query)}`;
    const results = await loadJson(url, controller.signal);
    if (requestId === lastRequestId && !controller.signal.aborted) {
      renderResults(results);
    }
  } catch (error) {
    if (requestId === lastRequestId && error.name !== 'AbortError') {
      renderError(error);
    }
  } finally {
    if (requestId === lastRequestId) setLoading(false);
  }
}
```

**Debounce** откладывает запуск поиска, например на 300 мс после последнего нажатия клавиши. Каждый новый ввод сбрасывает таймер. Так запросов становится меньше. Уже отправленные запросы при необходимости отменяют через `AbortController`.

## 4. Отмена запроса в React

В React контроллер создают внутри `useEffect`. Функция очистки вызывает `abort()` при смене URL и при удалении компонента со страницы. Перед записью результата или ошибки проверяют сигнал, чтобы старый запрос не изменил состояние.

```javascript
useEffect(() => {
  if (!url) {
    setState({ status: 'idle' });
    return;
  }

  const controller = new AbortController();
  setState({ status: 'loading' });

  loadJson(url, controller.signal)
    .then((data) => {
      if (!controller.signal.aborted) setState({ status: 'success', data });
    })
    .catch((error) => {
      if (!controller.signal.aborted && error.name !== 'AbortError') {
        setState({ status: 'error', error });
      }
    });

  return () => controller.abort();
}, [url]);
```

Если эффект использует другие параметры запроса, их тоже учитывают в списке зависимостей.

## 5. Повторная отправка формы

Чтобы двойной клик не запустил два запроса, обработчик проверяет `isSubmitting`, ставит его в `true` и блокирует кнопку. После `POST` он проверяет HTTP-статус. В блоке `finally` флаг сбрасывается, а кнопка снова становится доступной даже в случае ошибки.

Для важных операций полезна защита на сервере. Например, клиент посылает один и тот же ключ идемпотентности при повторе запроса. По нему сервер узнаёт, что операция уже была выполнена, и не выполняет её второй раз.

## 6. Общая функция для запросов

В `safeFetch` можно собрать повторяющуюся логику. Такая функция проверяет HTTP-статус, учитывает внешний сигнал и тайм-аут, читает тело по `Content-Type` и различает ошибки сервера, сбои сети и отмену.

Для отмены стоит выбрать один способ сообщить результат вызывающему коду, например отдельную ошибку или поле `{ aborted: true }`. `TypeError` требует контекста. Он может возникнуть и из-за сетевого сбоя, и из-за неверных параметров `fetch`.
