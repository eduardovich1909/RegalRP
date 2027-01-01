# REGAL RP

REGAL RP — многопользовательский RolePlay-проект для GTA V на платформе RAGE:MP с собственной игровой экономикой, системой транспорта, бизнесов, фракций и пользовательским интерфейсом.

## О проекте

- Персонажи, прогресс, задания и игровая экономика.
- Личный транспорт, парковки, автосалоны и обслуживание автомобилей.
- Недвижимость, бизнесы и фракции.
- Игровой интерфейс на Svelte с интеграцией через CEF.

Серверная логика реализована на C#, клиентские сценарии — на JavaScript. Проект находится в активной разработке; готовность конкретных систем подтверждается отдельными проверками.

## Сборка клиента

Перед запуском сервера соберите клиентскую часть и интерфейс из исходников. Требуется Node.js 20–24.

```bash
node scripts/build-client.cjs
```

Команда устанавливает зависимости из lock-файлов, собирает `client_packages/main.js` и локальный CEF в `client_packages/interface/build/`, а также обновляет ресурсы интерфейса. Старые скомпилированные файлы в Git не хранятся. Не запускайте сервер из чистого клона без сборки.

Серверная часть находится в `dotnet/resources/NeptuneEvo/`. Схема начальной базы — в `database/main.sql`, последующие миграции — в `database/migrations/`. Миграции применяются к собственной базе после резервного копирования и проверки на тестовой базе. Начиная с Stage 75B1, схема квитанций покупки личного транспорта поставляется отдельной добавочной миграцией, без переупаковки старого дампа.

Для чистой установки сначала импортируйте уже имеющуюся схему Stage 75A; для обновления проверьте, что предыдущие миграции применены. До запуска кода Stage 75B1 выполните отдельный шаг (значения подключения задаются оператором, пароль передаётся через защищённое окружение):

```bash
REGAL_DB_HOST=127.0.0.1 REGAL_DB_PORT=3306 REGAL_DB_USER=regal REGAL_DB_NAME=regal bash scripts/apply-personal-showroom-migration.sh
```

Скрипт только применяет `20261229_personal_showroom.sql` и проверяет наличие таблицы; повторный запуск безопасен. Начиная с Stage 75B2 после этого шага требуется также отдельная миграция автосалонов:

```bash
REGAL_DB_HOST=127.0.0.1 REGAL_DB_PORT=3306 REGAL_DB_USER=regal REGAL_DB_NAME=regal bash scripts/apply-personal-dealer-migration.sh
```

Она проверяет наличие схемы Stage 75B1 и применяет только `20261229_personal_dealer.sql`. Для Stage 76 после обеих миграций добавляется:

```bash
REGAL_DB_HOST=127.0.0.1 REGAL_DB_PORT=3306 REGAL_DB_USER=regal REGAL_DB_NAME=regal bash scripts/apply-state-business-purchase-migration.sh
```

Этот шаг проверяет предыдущие две таблицы и применяет только `20261229_state_business_purchase.sql`. Начиная со Stage 77 после предыдущих миграций применяется также схема платных улучшений семьи:

```bash
REGAL_DB_HOST=127.0.0.1 REGAL_DB_PORT=3306 REGAL_DB_USER=regal REGAL_DB_NAME=regal bash scripts/apply-organization-upgrade-migration.sh
```

Она проверяет обязательные предыдущие таблицы и применяет только `20261229_organization_upgrade.sql`. Для Stage 77B после неё также выполните:

```bash
REGAL_DB_HOST=127.0.0.1 REGAL_DB_PORT=3306 REGAL_DB_USER=regal REGAL_DB_NAME=regal bash scripts/apply-organization-option-migration.sh
```

Для Stage 77C затем применяется отдельная схема передачи лидерства:

```bash
REGAL_DB_HOST=127.0.0.1 REGAL_DB_PORT=3306 REGAL_DB_USER=regal REGAL_DB_NAME=regal bash scripts/apply-organization-leader-migration.sh
```

Для Stage 78 после неё примените отдельную схему тюнинга:

```bash
REGAL_DB_HOST=127.0.0.1 REGAL_DB_PORT=3306 REGAL_DB_USER=regal REGAL_DB_NAME=regal bash scripts/apply-vehicle-tuning-migration.sh
```

Для Stage 79A после неё примените схему платных улучшений дома:

```bash
REGAL_DB_HOST=127.0.0.1 REGAL_DB_PORT=3306 REGAL_DB_USER=regal REGAL_DB_NAME=regal bash scripts/apply-house-upgrade-migration.sh
```

Для Stage 79B после неё примените схему платных уровней гаража:

```bash
REGAL_DB_HOST=127.0.0.1 REGAL_DB_PORT=3306 REGAL_DB_USER=regal REGAL_DB_NAME=regal bash scripts/apply-garage-upgrade-migration.sh
```

Для Stage 80A после неё примените схему покупки и продажи мебели:

```bash
REGAL_DB_HOST=127.0.0.1 REGAL_DB_PORT=3306 REGAL_DB_USER=regal REGAL_DB_NAME=regal bash scripts/apply-furniture-trade-migration.sh
```

Для Stage 80B после неё примените схему крафта мебели:

```bash
REGAL_DB_HOST=127.0.0.1 REGAL_DB_PORT=3306 REGAL_DB_USER=regal REGAL_DB_NAME=regal bash scripts/apply-furniture-craft-migration.sh
REGAL_DB_HOST=127.0.0.1 REGAL_DB_PORT=3306 REGAL_DB_USER=regal REGAL_DB_NAME=regal bash scripts/apply-org-evac-migration.sh
REGAL_DB_HOST=127.0.0.1 REGAL_DB_PORT=3306 REGAL_DB_USER=regal REGAL_DB_NAME=regal bash scripts/apply-impound-migration.sh
REGAL_DB_HOST=127.0.0.1 REGAL_DB_PORT=3306 REGAL_DB_USER=regal REGAL_DB_NAME=regal bash scripts/apply-carwash-migration.sh
REGAL_DB_HOST=127.0.0.1 REGAL_DB_PORT=3306 REGAL_DB_USER=regal REGAL_DB_NAME=regal bash scripts/apply-clothes-purchase-migration.sh
REGAL_DB_HOST=127.0.0.1 REGAL_DB_PORT=3306 REGAL_DB_USER=regal REGAL_DB_NAME=regal bash scripts/apply-appearance-purchase-migration.sh
REGAL_DB_HOST=127.0.0.1 REGAL_DB_PORT=3306 REGAL_DB_USER=regal REGAL_DB_NAME=regal bash scripts/apply-pet-purchase-migration.sh
REGAL_DB_HOST=127.0.0.1 REGAL_DB_PORT=3306 REGAL_DB_USER=regal REGAL_DB_NAME=regal bash scripts/apply-virtual-catalog-migration.sh
REGAL_DB_HOST=127.0.0.1 REGAL_DB_PORT=3306 REGAL_DB_USER=regal REGAL_DB_NAME=regal bash scripts/apply-virtual-serial-migration.sh
REGAL_DB_HOST=127.0.0.1 REGAL_DB_PORT=3306 REGAL_DB_USER=regal REGAL_DB_NAME=regal bash scripts/apply-house-invite-migration.sh
```

Эти шаги добавляют только квитанции изменения типа и виртуальных игровых флагов (`20261229_organization_option.sql`) и передачи лидерства (`20261229_organization_leader.sql`). Сервер проверяет обе схемы до готовности к игре и не создаёт её автоматически. Не импортируйте `main.sql` поверх действующей базы.

## Автосервис парковки

Новый публичный сервис по умолчанию выключен до проверки координат будки и мест доставки. Для установки примените отдельную idempotent-миграцию квитанций и выполните [чек-лист подключения](docs/public-parking-activation.md). Старые частные гаражи и эвакуация не изменены.

## Ресурсы интерфейса

Клиент использует только упакованный интерфейс и локальные ресурсы `client_packages/interface/cloud/`. Подготовленные изображения и звуки проекта можно положить в эту папку с сохранением относительных путей и повторить сборку. Неизвестные изображения отображаются нейтральной заглушкой, отсутствующий звук не воспроизводится. Внешние радиостанции по умолчанию не настроены.

## Проверка

```bash
bash scripts/verify-code.sh
```

Автоматические проверки и изолированные сборки не заменяют тестирование с настоящим клиентом GTA V.

## Участие в разработке

См. [CONTRIBUTING.md](CONTRIBUTING.md). Об уязвимостях сообщайте конфиденциально согласно [SECURITY.md](SECURITY.md).

## Лицензия и авторство

MIT применяется исключительно к собственным материалам, прямо указанным в [LICENSE](LICENSE). Унаследованный код, сторонние библиотеки, игровые ресурсы и товарные знаки не перелицензируются. Происхождение компонентов и статус прав описаны в [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). Репозиторий в целом не заявлен как полностью открытый исходный код.
