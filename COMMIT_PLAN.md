# План будущих коммитов

Основа — рабочая копия ветки `main` на `0468c41`. Даты условные, указаны по времени Саратова (UTC+4) только для моделирования последовательности. Команды приведены для ручного выполнения из корня проекта. Они не меняют даты коммитов. Индекс и история при подготовке плана не изменялись.

В план включены изменения относительно исходного состояния ветки, в том числе заготовки, уже находившиеся в рабочем каталоге. В первом этапе объединены взаимозависимые изменения серверного ядра. Старая точка входа и перенесённые из настольного приложения сервисы не собираются независимо с новыми контрактами. Контроллеры добавляются после регистрации авторизации.

### 1. Restore the ASP.NET Core backend with SQLite and authenticated sessions

Условная дата 2026-12-29, 10:00. Основа — `0468c41`. Этап не зависит от последующих HTTP-контроллеров.

- `KidsOrganizationAppApi.csproj`, `.gitignore` — пакеты EF Core, SQLite и SwaggerGen, исключения для БД, секретов и файлов тестов.
- `Controllers/WeatherForecastController.cs`, `WeatherForecast.cs`, `Service/ThemeService.cs`, `Service/WindowService.cs` — учесть существующее удаление примера и служб графического интерфейса.
- `Domain/Child.cs`, `Domain/Parent.cs`, `Domain/Contact.cs`, `Domain/FullName.cs` — даты рождения, статус, ФИО, контакты и инварианты семейных связей.
- `Domain/Event.cs`, `Configuration/EventConfiguration.cs`, `Domain/Document.cs`, `Domain/DocumentContent.cs` — время в UTC, типы документов и отдельная таблица вложений.
- `Domain/UserAccount.cs`, `AppDbContext.cs`, `Configuration/DatabaseSetup.cs` — учётные записи, индекс сессий, внешние ключи, обновление существующей схемы и ограничение числа родителей.
- `Repository/Queries.cs` и восемь файлов репозиториев и интерфейсов из команды ниже — фильтры, постраничное чтение, загрузка связей, проверка данных при сохранении.
- `Service/DTO/ParentDTO.cs`, `Service/Mapper/ChildMapper.cs`, `Service/Mapper/ParentMapper.cs`, `Service/Mapper/EventMapper.cs` — преобразование полей, статусов, документов и связей.
- `Service/ChildService.cs`, `Service/ParentService.cs`, `Service/FamilyService.cs`, `Service/EventService.cs` — операции с людьми, семьями и мероприятиями.
- `Service/DocumentService.cs`, `Service/ExportService.cs` — проверка содержимого, хранение в SQLite, выгрузка реестров и вложений.
- `Service/AccountService.cs` и `Service/DTO/AccountDTO.cs` — первый администратор, пароли, управление сессиями и правами.
- `Program.cs`, `Configuration/SessionHandler.cs`, `Configuration/ApiExceptionHandler.cs`, `Configuration/ApiOperationFilter.cs` — регистрация сервисов, проверка токенов, HTTPS, лимиты входа, журналирование, ошибки и OpenAPI.

```powershell
git add -- .gitignore KidsOrganizationAppApi.csproj Program.cs AppDbContext.cs
git add -- Controllers/WeatherForecastController.cs WeatherForecast.cs Service/ThemeService.cs Service/WindowService.cs
git add -- Domain/Child.cs Domain/Parent.cs Domain/Contact.cs Domain/FullName.cs Domain/Event.cs Domain/Document.cs Domain/DocumentContent.cs Domain/UserAccount.cs
git add -- Configuration/EventConfiguration.cs Configuration/DatabaseSetup.cs Configuration/SessionHandler.cs Configuration/ApiExceptionHandler.cs Configuration/ApiOperationFilter.cs
git add -- Repository/Queries.cs Repository/ChildRepository.cs Repository/ParentRepository.cs Repository/EventRepository.cs Repository/DocumentRepository.cs
git add -- Repository/Interface/IChildRepository.cs Repository/Interface/IParentRepository.cs Repository/Interface/IEventRepository.cs Repository/Interface/IDocumentRepository.cs
git add -- Service/DTO/ParentDTO.cs Service/DTO/AccountDTO.cs Service/Mapper/ChildMapper.cs Service/Mapper/ParentMapper.cs Service/Mapper/EventMapper.cs
git add -- Service/ChildService.cs Service/ParentService.cs Service/FamilyService.cs Service/EventService.cs Service/DocumentService.cs Service/ExportService.cs Service/AccountService.cs
```

### 2. Expose login, password and account management endpoints

Условная дата 2026-12-29, 15:00. Зависит от этапа 1.

`Controllers/AuthController.cs` — вход, текущий пользователь, смена пароля и выход. `Controllers/UsersController.cs` — список, создание и чтение пользователей, настройка прав и сброс пароля администратором.

```powershell
git add -- Controllers/AuthController.cs Controllers/UsersController.cs
```

### 3. Add child and parent records with validated search filters

Условная дата 2026-12-30, 09:30. Использует ядро этапа 1 и вход из этапа 2.

`Controllers/PersonRequest.cs` разделяет входные данные ребёнка и родителя. `Controllers/ChildrenController.cs` и `Controllers/ParentsController.cs` реализуют чтение, фильтры, создание, изменение и удаление карточек с проверкой роли.

```powershell
git add -- Controllers/PersonRequest.cs Controllers/ChildrenController.cs Controllers/ParentsController.cs
```

### 4. Manage families and preserve shared parents on deletion

Условная дата 2026-12-30, 14:00. Зависит от этапа 3, использует его DTO и маршрут карточки ребёнка.

`Controllers/FamiliesController.cs` — регистрация семьи, навигация в обоих направлениях, привязка, отвязка и удаление семьи с сохранением общих родителей.

```powershell
git add -- Controllers/FamiliesController.cs
```

### 5. Add event management and date range queries

Условная дата 2026-12-31, 10:00. Зависит от этапов 1 и 2. Не требует семейных маршрутов.

`Controllers/EventsController.cs` — карточки мероприятий, фильтрация по названию и периоду, разграничение чтения, записи и удаления.

```powershell
git add -- Controllers/EventsController.cs
```

### 6. Expose protected document transfers and archive export

Условная дата 2026-12-31, 14:30. Требуются этапы 1–3 и 5 для создания владельцев, этап 4 для полного сценария архива семьи.

`Controllers/DocumentsController.cs` — метаданные, загрузка, чтение, замена содержимого, смена типа и удаление. `Controllers/ExportController.cs` — выгрузка ZIP только для администратора.

```powershell
git add -- Controllers/DocumentsController.cs Controllers/ExportController.cs
```

### 7. Exercise API contracts, permissions and SQLite upgrades

Условная дата 2027-01-04, 11:00. Зависит от этапов 1–6.

`tests/api_smoke.py` запускает сервер с временной БД и проверяет все операции, роли, конкурентные изменения, перезапуск, HTTPS и схему OpenAPI. `KidsOrganizationAppApi.http` содержит запросы ко всем операциям. Тест сверяет маршруты с этим файлом.

```powershell
git add -- tests/api_smoke.py KidsOrganizationAppApi.http
```

### 8. Document API setup, access rules and verification

Условная дата 2027-01-04, 15:00. Зависит от этапа 7 и результатов проверки на целевых зависимостях.

`API.md` описывает запуск, переход со старой базы, права, маршруты, форматы, ограничения и тесты. `COMMIT_PLAN.md` фиксирует состав этапов.

```powershell
git add -- API.md COMMIT_PLAN.md
```

## Проверка до публикации

- Проверить состав каждого этапа через `git diff --cached --stat` и `git diff --cached --check`. Файлы `.codex/` и старый черновик `COMMITS.md` не входят в план. Не добавлять локальную БД, сертификаты и конфигурацию с паролями.
- В среде с доступом к NuGet восстановить проект без переопределения `SQLiteBundleVersion`, подтвердить выбор версии 3.0.5 и проверить транзитивные пакеты.
- Выполнить Release-сборку с предупреждениями как ошибками и запустить `tests/api_smoke.py` для Release с доступным OpenSSL. Проверить, что сценарий HTTPS выполнялся.
