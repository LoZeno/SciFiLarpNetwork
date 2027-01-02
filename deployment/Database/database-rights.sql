-- The rights of the two users in one database. prepare-database.sql runs this; it sets the variables and both users exist.

BEGIN;

ALTER DATABASE :"database" OWNER TO :"maintenance_user";
REVOKE ALL ON DATABASE :"database" FROM PUBLIC, :"runtime_user" CASCADE;
GRANT CONNECT ON DATABASE :"database" TO :"runtime_user";

-- On a server upgraded from PostgreSQL 14 or older, the schema can belong to another user than the database. The runtime
-- user may be the one the backend used before, so it first loses every right it has.
ALTER SCHEMA public OWNER TO :"maintenance_user";
REVOKE ALL ON SCHEMA public FROM PUBLIC, :"runtime_user" CASCADE;
GRANT USAGE ON SCHEMA public TO :"runtime_user";

-- What an earlier user created goes to the maintenance user, which could not update it otherwise. A sequence of a table
-- column follows its table, and what belongs to an extension stays with the extension.
SET LOCAL scifilarp.maintenance_user = :'maintenance_user';
DO $$
DECLARE
    maintenance_user text := current_setting('scifilarp.maintenance_user');
    command text;
BEGIN
    FOR command IN
        SELECT format('ALTER %s %I.%I OWNER TO %I',
                CASE relation.relkind
                    WHEN 'S' THEN 'SEQUENCE' WHEN 'v' THEN 'VIEW' WHEN 'm' THEN 'MATERIALIZED VIEW' ELSE 'TABLE'
                END, 'public', relation.relname, maintenance_user)
        FROM pg_class relation
        WHERE relation.relnamespace = 'public'::regnamespace
            AND relation.relkind IN ('r', 'p', 'S', 'v', 'm')
            AND relation.relowner <> quote_ident(maintenance_user)::regrole
            AND NOT EXISTS (
                SELECT FROM pg_depend dependency
                WHERE dependency.classid = 'pg_class'::regclass AND dependency.objid = relation.oid
                    AND (dependency.deptype = 'e' OR (relation.relkind = 'S' AND dependency.deptype IN ('a', 'i'))))
        UNION ALL
        SELECT format('ALTER ROUTINE %s OWNER TO %I', routine.oid::regprocedure, maintenance_user)
        FROM pg_proc routine
        WHERE routine.pronamespace = 'public'::regnamespace
            AND routine.proowner <> quote_ident(maintenance_user)::regrole
            AND NOT EXISTS (
                SELECT FROM pg_depend dependency
                WHERE dependency.classid = 'pg_proc'::regclass AND dependency.objid = routine.oid
                    AND dependency.deptype = 'e')
    LOOP
        EXECUTE command;
    END LOOP;
END $$;

REVOKE ALL ON ALL TABLES IN SCHEMA public FROM PUBLIC, :"runtime_user" CASCADE;
REVOKE ALL ON ALL SEQUENCES IN SCHEMA public FROM PUBLIC, :"runtime_user" CASCADE;

-- Rights on what the maintenance user creates later, from an earlier set-up.
ALTER DEFAULT PRIVILEGES FOR ROLE :"maintenance_user" REVOKE ALL ON TABLES FROM PUBLIC, :"runtime_user";
ALTER DEFAULT PRIVILEGES FOR ROLE :"maintenance_user" REVOKE ALL ON SEQUENCES FROM PUBLIC, :"runtime_user";
ALTER DEFAULT PRIVILEGES FOR ROLE :"maintenance_user" REVOKE ALL ON ROUTINES FROM :"runtime_user";
ALTER DEFAULT PRIVILEGES FOR ROLE :"maintenance_user" IN SCHEMA public REVOKE ALL ON TABLES FROM PUBLIC, :"runtime_user";
ALTER DEFAULT PRIVILEGES FOR ROLE :"maintenance_user" IN SCHEMA public REVOKE ALL ON SEQUENCES FROM PUBLIC, :"runtime_user";
ALTER DEFAULT PRIVILEGES FOR ROLE :"maintenance_user" IN SCHEMA public REVOKE ALL ON ROUTINES FROM :"runtime_user";

-- The same rights twice: on what exists now, and on what the maintenance user creates later.
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO :"runtime_user";
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO :"runtime_user";
GRANT EXECUTE ON ALL ROUTINES IN SCHEMA public TO :"runtime_user";

ALTER DEFAULT PRIVILEGES FOR ROLE :"maintenance_user" IN SCHEMA public
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO :"runtime_user";
ALTER DEFAULT PRIVILEGES FOR ROLE :"maintenance_user" IN SCHEMA public
    GRANT USAGE, SELECT ON SEQUENCES TO :"runtime_user";
ALTER DEFAULT PRIVILEGES FOR ROLE :"maintenance_user" IN SCHEMA public
    GRANT EXECUTE ON ROUTINES TO :"runtime_user";

COMMIT;
