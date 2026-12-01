-- Патч 001: исправления авторизации (запускать на уже созданной БД)
-- mysql -u root -p waterroute < patch_001_auth.sql
SET NAMES utf8mb4;
DELIMITER $$

DROP PROCEDURE IF EXISTS `sp_auth_login`$$
CREATE PROCEDURE `sp_auth_login`(
    IN p_email VARCHAR(255),
    IN p_password_plain VARCHAR(255)
)
BEGIN
    DECLARE v_id INT;
    DECLARE v_hash VARCHAR(255);
    DECLARE v_role_id INT;
    DECLARE v_active TINYINT;
    DECLARE v_full_name VARCHAR(255);
    DECLARE v_role_code VARCHAR(50);
    DECLARE v_email VARCHAR(255);

    SELECT u.`id`, u.`password_hash`, u.`role_id`, u.`active`, u.`full_name`, r.`code`, u.`email`
    INTO v_id, v_hash, v_role_id, v_active, v_full_name, v_role_code, v_email
    FROM `users` u
    JOIN `roles` r ON r.`id` = u.`role_id`
    WHERE u.`email` = p_email
    LIMIT 1;

    IF v_id IS NULL THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Пользователь не найден';
    END IF;

    IF v_active = 0 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Учётная запись деактивирована';
    END IF;

    -- bcrypt проверка в приложении (C#), здесь только возвращаем хеш для сверки
    SELECT v_id AS `user_id`, v_full_name AS `full_name`, v_email AS `email`, v_role_id AS `role_id`,
           v_role_code AS `role_code`, v_hash AS `password_hash`;
END$$

DROP PROCEDURE IF EXISTS `sp_auth_validate_session`$$
CREATE PROCEDURE `sp_auth_validate_session`(
    IN p_user_id INT,
    IN p_session_token VARCHAR(255)
)
BEGIN
    DECLARE v_active TINYINT;
    SELECT `active` INTO v_active FROM `users` WHERE `id` = p_user_id;
    IF v_active IS NULL OR v_active = 0 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Сессия недействительна';
    END IF;
    -- Токен проверяется в приложении (защищённый локальный storage)
    SELECT u.`id` AS `user_id`, u.`full_name` AS `full_name`, u.`email` AS `email`, r.`code` AS `role_code`
    FROM `users` u
    JOIN `roles` r ON r.`id` = u.`role_id`
    WHERE u.`id` = p_user_id;
END$$

DELIMITER ;

-- Тестовые пользователи: пароль password123 (в старом seed.sql стоял хеш пароля "password")
UPDATE `users` SET `password_hash` = '$2b$10$OK7Ldv5uqG2FlLuIDAgiV.7ZC.q4DR9qB3Cf4ZsbZGZxWpfA6SOw.'
WHERE `password_hash` = '$2y$10$92IXUNpkjO0rOQ5byMi.Ye4oKoEa3Ro9llC/.og/at2.uheWG/igi';
