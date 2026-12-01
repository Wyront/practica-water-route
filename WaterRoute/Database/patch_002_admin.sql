-- Патч 002: функции администратора (редактирование пользователей, списки справочников)
-- Запуск после procedures.sql: mysql -u root -p waterroute < patch_002_admin.sql
SET NAMES utf8mb4;

-- Триггеры аудита (trg_audit_user_role_change / trg_audit_user_deactivate) пишут в notes значение 'user',
-- которого не было в ENUM: из-за этого смена роли и деактивация пользователя падали с ошибкой
-- «Data truncated for column 'target_type'».
ALTER TABLE `notes` MODIFY `target_type` ENUM('route','order','delivery','user') NULL;

DELIMITER $$

DROP PROCEDURE IF EXISTS `sp_user_update`$$
CREATE PROCEDURE `sp_user_update`(
    IN p_user_id INT,
    IN p_full_name VARCHAR(255),
    IN p_email VARCHAR(255),
    IN p_phone VARCHAR(50),
    IN p_role_code VARCHAR(50),
    IN p_active TINYINT,
    IN p_requestor_id INT
)
BEGIN
    DECLARE v_role_id INT;
    DECLARE v_old_role_id INT;

    IF NOT EXISTS (SELECT 1 FROM `users` WHERE `id` = p_user_id) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Пользователь не найден';
    END IF;
    SELECT `id` INTO v_role_id FROM `roles` WHERE `code` = p_role_code;
    IF v_role_id IS NULL THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Роль не найдена';
    END IF;
    IF EXISTS (SELECT 1 FROM `users` WHERE `email` = p_email AND `id` <> p_user_id) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'E-mail уже занят';
    END IF;
    IF p_phone IS NOT NULL AND EXISTS (SELECT 1 FROM `users` WHERE `phone` = p_phone AND `id` <> p_user_id) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Телефон уже занят';
    END IF;

    SELECT `role_id` INTO v_old_role_id FROM `users` WHERE `id` = p_user_id;
    IF p_user_id = p_requestor_id AND (p_active = 0 OR v_role_id <> v_old_role_id) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Нельзя менять свою роль или деактивировать себя';
    END IF;

    UPDATE `users`
       SET `full_name` = p_full_name, `email` = p_email, `phone` = p_phone,
           `role_id` = v_role_id, `active` = p_active
     WHERE `id` = p_user_id;
END$$

-- Все записи справочника (включая неактивные) для окна администратора.
DROP PROCEDURE IF EXISTS `sp_directory_list`$$
CREATE PROCEDURE `sp_directory_list`(IN p_type VARCHAR(30))
BEGIN
    CASE p_type
        WHEN 'payment' THEN
            SELECT `id`, `code`, `name`, `active` FROM `payment_methods` ORDER BY `id`;
        WHEN 'water_type' THEN
            SELECT `id`, `name`, `volume_l`, `active` FROM `water_types` ORDER BY `id`;
        WHEN 'product' THEN
            SELECT p.`id`, p.`sku`, p.`name`, p.`water_type_id`, w.`name` AS `water_type_name`,
                   p.`price_kopecks`, p.`returnable`, p.`capacity_units`, p.`active`
            FROM `products` p JOIN `water_types` w ON w.`id` = p.`water_type_id`
            ORDER BY p.`id`;
        WHEN 'warehouse' THEN
            SELECT `id`, `name`, `address`, `latitude`, `longitude`, `active` FROM `warehouses` ORDER BY `id`;
        WHEN 'vehicle' THEN
            SELECT `id`, `plate`, `model`, `capacity_units`, `active` FROM `vehicles` ORDER BY `id`;
        ELSE
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Неизвестный справочник';
    END CASE;
END$$

DELIMITER ;
