-- 1. Таблица ролей
CREATE TABLE IF NOT EXISTS roles (
    id SERIAL PRIMARY KEY,
    name VARCHAR(50) NOT NULL UNIQUE
);

INSERT INTO roles (name) VALUES ('R_USER') ON CONFLICT DO NOTHING;

-- 2. Таблица пользователей
CREATE TABLE IF NOT EXISTS users (
    id SERIAL PRIMARY KEY,
    first_name VARCHAR(20) NOT NULL CHECK (char_length(first_name) BETWEEN 3 AND 20),
    last_name VARCHAR(20) NOT NULL CHECK (char_length(last_name) BETWEEN 3 AND 20),
    username VARCHAR(20) NOT NULL UNIQUE CHECK (char_length(username) BETWEEN 3 AND 20),
    phone VARCHAR(12) NOT NULL UNIQUE CHECK (phone ~ '^\+[0-9]{11}$'),
    birth_day DATE NOT NULL,
    password_hash VARCHAR(255) NOT NULL,
    avatar_url TEXT NULL,
    status VARCHAR(20) NOT NULL DEFAULT 'ACTIVE',
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- 3. Связующая таблица ролей пользователей
CREATE TABLE IF NOT EXISTS user_roles (
    id SERIAL PRIMARY KEY,
    user_id INTEGER NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    role_id INTEGER NOT NULL REFERENCES roles(id) ON DELETE CASCADE,
    UNIQUE (user_id, role_id)
);

-- 4. Таблица токенов авторизации (X-Auth-Token)
CREATE TABLE IF NOT EXISTS user_tokens (
    id SERIAL PRIMARY KEY,
    user_id INTEGER NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    token VARCHAR(255) NOT NULL UNIQUE,
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- 5. Таблица постов
CREATE TABLE IF NOT EXISTS posts (
    id SERIAL PRIMARY KEY,
    user_id INTEGER NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    title VARCHAR(40) NOT NULL CHECK (char_length(title) BETWEEN 1 AND 40),
    description VARCHAR(100) NOT NULL CHECK (char_length(description) BETWEEN 1 AND 100),
    content VARCHAR(1000) NOT NULL CHECK (char_length(content) BETWEEN 1 AND 1000),
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- 6. Таблица изображений к постам
CREATE TABLE IF NOT EXISTS post_images (
    id SERIAL PRIMARY KEY,
    post_id INTEGER NOT NULL UNIQUE REFERENCES posts(id) ON DELETE CASCADE,
    cdn_url TEXT NOT NULL,
    uploaded_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_user_tokens_token ON user_tokens(token);
CREATE INDEX IF NOT EXISTS idx_posts_created_at ON posts(created_at DESC);
