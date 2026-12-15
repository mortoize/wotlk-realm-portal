-- Operator-run EXAMPLE. Adapt database/user names and passwords before use.
-- Does not alter AzerothCore schemas, accounts, credentials or GM permissions.
CREATE DATABASE IF NOT EXISTS `realmportal` CHARACTER SET utf8mb4 COLLATE utf8mb4_bin;
CREATE USER IF NOT EXISTS 'realmportal'@'%' IDENTIFIED BY 'REPLACE_PORTAL_PASSWORD';
GRANT ALL PRIVILEGES ON `realmportal`.* TO 'realmportal'@'%';

CREATE USER IF NOT EXISTS 'realmportal_native'@'%' IDENTIFIED BY 'REPLACE_NATIVE_PASSWORD';
GRANT SELECT ON `acore_auth`.* TO 'realmportal_native'@'%';
GRANT INSERT ON `acore_auth`.`account` TO 'realmportal_native'@'%';
GRANT INSERT ON `acore_auth`.`realmcharacters` TO 'realmportal_native'@'%';
GRANT UPDATE (`totp_secret`,`email`,`salt`,`verifier`,`session_key`)
    ON `acore_auth`.`account` TO 'realmportal_native'@'%';
-- Repeat the existing read grants for each configured realm.
GRANT SELECT ON `acore_characters`.* TO 'realmportal_native'@'%';
GRANT SELECT ON `acore_world`.* TO 'realmportal_native'@'%';
-- Do NOT grant runtime INSERT/UPDATE/DELETE on account_access.
-- First-admin creation uses a separate, one-time operator connection in /setup.
