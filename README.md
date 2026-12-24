# TopTest — веб-приложение для ведения блога и публикации постов

Учебный проект в рамках производственной практики. Представляет собой full-stack веб-приложение с регистрацией, авторизацией по токену (`X-Auth-Token`), публикацией постов с изображениями и просмотром ленты.

---

## Ссылки и артефакты проекта
* **Макеты дизайна (Figma):** [Открыть дизайн-макеты](https://figma.com)
* **Спецификация API (Swagger):** файл [`openapi.yaml`](./openapi.yaml) (после запуска сервера интерактивный Swagger UI доступен по адресу `http://localhost:8000/swagger`)
* **Схема БД и диаграммы:** папка [`docs/`](./docs) (`init.sql`, ER-диаграмма с учетом ролей пользователей и Sequence-диаграммы)
* **Автотесты и отчеты:** папка [`tests/`](./tests) (юнит-тесты `xUnit`, E2E-тесты `Playwright` и HTML-отчет [`e2e-report.html`](./tests/e2e-report.html))

---

## Технологический стек
* **Backend:** C# (.NET 10, ASP.NET Core Web API), Swashbuckle (Swagger UI), Npgsql
* **База данных:** PostgreSQL (таблицы `roles`, `users`, `user_roles`, `user_tokens`, `posts`, `post_images`)
* **Frontend:** HTML5, CSS3 (адаптивная верстка по макетам Figma), Vanilla JavaScript (Fetch API)
* **Тестирование:** xUnit (модульные тесты ФЛК и API), Coverlet / ReportGenerator (покрытие кода >80%), Microsoft Playwright (сквозные E2E-тесты)

---

## Структура репозитория
```text
TopTest/
├── backend/
│   └── TopTestApi/              # Серверная часть ASP.NET Core + статика wwwroot/
│       ├── Controllers/         # AuthController.cs и PostsController.cs
│       ├── Models/              # Модели данных
│       └── wwwroot/             # Веб-страницы клиента и папка загрузок uploads/
├── frontend/                    # Исходный код страниц (login, registration, blog, create-post, post)
├── docs/                        # SQL-скрипт init.sql, ER- и Sequence-диаграммы
├── tests/
│   ├── TopTestApi.Tests/        # Юнит-тесты (UnitTest1.cs) и E2E-тесты (E2ETests.cs)
│   └── e2e-report.html          # Отчет о прохождении E2E-тестов Playwright
├── openapi.yaml                 # Спецификация OpenAPI 3.0
└── README.md                    # Описание проекта и инструкция по запуску
```

---

## Инструкция по локальному запуску проекта

### 1. Подготовка базы данных (PostgreSQL)
1. Убедитесь, что на компьютере запущен сервер **PostgreSQL** (порт `5432`).
2. Создайте базу данных с именем `toptest` через **pgAdmin 4** или в терминале:
   ```bash
   psql -U postgres -c "CREATE DATABASE toptest;"
   ```
3. Примените SQL-скрипт создания таблиц и базовой роли `R_USER` из папки `docs/`:
   ```bash
   psql -U postgres -d toptest -f docs/init.sql
   ```
4. Проверьте строку подключения в файле `backend/TopTestApi/appsettings.json` и при необходимости укажите свой пароль от PostgreSQL в параметре `Password=...`.

### 2. Запуск Backend и Frontend
Сервер ASP.NET Core одновременно обслуживает REST API и раздает статические страницы клиентской части из директории `wwwroot/`.

1. Откройте терминал и перейдите в папку серверного проекта:
   ```bash
   cd backend/TopTestApi
   ```
2. Запустите сервер:
   ```bash
   dotnet run
   ```
   *(Если в рабочей среде заблокирован запуск `.exe`, выполните `dotnet build` и запустите через `dotnet bin\Debug\net10.0\TopTestApi.dll`).*
3. После появления в консоли строки `Now listening on: http://localhost:8000` откройте в браузере:
   * **Регистрация пользователя:** `http://localhost:8000/registration.html`
   * **Авторизация (Вход):** `http://localhost:8000/login.html`
   * **Лента постов Блога:** `http://localhost:8000/blog.html`
   * **Интерактивный Swagger UI:** `http://localhost:8000/swagger`

---

## Запуск автотестов

### 1. Юнит-тесты и замер покрытия (xUnit + Coverlet)
```bash
cd tests/TopTestApi.Tests
dotnet test --filter "FullyQualifiedName~ApiControllersTests" --collect:"XPlat Code Coverage"
```

### 2. Сквозные E2E-тесты (Playwright)
*(Перед запуском убедитесь, что сервер запущен на `http://localhost:8000`)*:
```bash
cd tests/TopTestApi.Tests
dotnet test --filter "FullyQualifiedName~E2ETests" --logger:"html;LogFileName=e2e-report.html"
```
