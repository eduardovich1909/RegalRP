CREATE TABLE IF NOT EXISTS organization_leader_receipts (
 operation char(32) NOT NULL PRIMARY KEY, actor int NOT NULL, target int NOT NULL, login varchar(50) NOT NULL, target_login varchar(50) NOT NULL,
 actor_name varchar(50) NOT NULL,target_name varchar(50) NOT NULL,org_id int NOT NULL,org_name varchar(30) NOT NULL,
 old_rank int NOT NULL,target_rank int NOT NULL,joined datetime NOT NULL,target_joined datetime NOT NULL,price int NOT NULL,cash int NOT NULL,rb_before int NOT NULL,rb_after int NOT NULL,
 created datetime NOT NULL,published tinyint(1) NOT NULL DEFAULT 0,
 KEY ix_org_leader_actor(actor,published),KEY ix_org_leader_target(target,published),KEY ix_org_leader_org(org_id,published),KEY ix_org_leader_login(login,published),KEY ix_org_leader_target_login(target_login,published),
 CHECK(actor>0 AND target>0 AND actor<>target AND org_id>0 AND price>=0 AND cash>=0 AND rb_after>=0 AND rb_before-rb_after=price AND old_rank BETWEEN 0 AND 127 AND target_rank BETWEEN 0 AND 127)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;
