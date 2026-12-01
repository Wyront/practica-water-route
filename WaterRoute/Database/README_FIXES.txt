WaterRoute — база данных, состав экспорта (MySQL 8.0)

Комплект экспорта — ровно шесть файлов:

1. schema.sql        — таблицы, индексы, представления, ограничения
2. seed.sql          — демонстрационные данные (согласованные остатки, резервы, маршруты, уведомления)
3. procedures.sql    — функции и хранимые процедуры (вся бизнес-логика)
4. triggers.sql      — триггеры защиты инвариантов и аудита
5. patch_001_auth.sql — вход/пароли (bcrypt-хеши демонстрационных пользователей)
6. patch_002_admin.sql — процедуры администрирования пользователей и справочников

Порядок импорта для новой базы:
    mysql -u root -p -e "CREATE DATABASE waterroute CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci;"
    mysql -u root -p waterroute < schema.sql
    mysql -u root -p waterroute < seed.sql
    mysql -u root -p waterroute < procedures.sql
    mysql -u root -p waterroute < triggers.sql
    mysql -u root -p waterroute < patch_001_auth.sql
    mysql -u root -p waterroute < patch_002_admin.sql

Примечания:
- Все скрипты повторяемо импортируются: объекты создаются через DROP ... IF EXISTS, данные seed.sql очищаются DELETE.
- Патчи 003–006 больше не нужны: их изменения вошли в procedures.sql и triggers.sql (проверено импортом с нуля).
- Демонстрационные пользователи: admin@water.test, disp@water.test, wh@water.test,
  courier1@water.test, client1@water.test; пароль — password123.
- appsettings.json: сервер, порт, база и учётная запись MySQL. Порт по умолчанию 3306;
  при локальном портативном экземпляре укажите свой порт (например, 3307).
