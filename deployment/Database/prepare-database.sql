-- Prepares PostgreSQL for Sci-Fi LARP Network: two users, and the database they share. It is
-- guaranteed on PostgreSQL 19 only. On another version, make the database, the users and their rights yourself.
--
--   * the maintenance user owns the database and everything in it. Only an operator uses it, for 'db-apply';
--   * the runtime user is the one the backend runs with. It can read and write data, and change nothing else.
--
-- Run it with psql, as a superuser, from any folder:
--
--   psql -h localhost -U postgres -d postgres -f prepare-database.sql
--
-- It asks for a password for each user that has none. To pass them in instead, for example from an installer, set the
-- environment variables SCIFILARP_MAINTENANCE_PASSWORD and SCIFILARP_RUNTIME_PASSWORD; they also replace the passwords
-- of users that exist. To use other names, add -v database=... -v maintenance_user=... -v runtime_user=...
--
-- It can run again at any time. On a database the backend used with one user, it gives every table, sequence and function
-- to the maintenance user: stop the backend first.

\set ON_ERROR_STOP on
\set QUIET on

\if :{?database} \else \set database scifilarpnetwork \endif
\if :{?maintenance_user} \else \set maintenance_user scifilarp_maintenance \endif
\if :{?runtime_user} \else \set runtime_user scifilarp_runtime \endif
\getenv maintenance_password SCIFILARP_MAINTENANCE_PASSWORD
\getenv runtime_password SCIFILARP_RUNTIME_PASSWORD
-- An empty password would delete the one a user has, so it counts as not given.
\if :{?maintenance_password} \else \set maintenance_password '' \endif
\if :{?runtime_password} \else \set runtime_password '' \endif

SELECT :'maintenance_user' = :'runtime_user' AS same_user \gset
\if :same_user
    DO $$ BEGIN RAISE EXCEPTION 'The maintenance user and the runtime user must be two different users.'; END $$;
\endif
SELECT EXISTS (
    SELECT FROM pg_roles WHERE rolname IN (:'maintenance_user', :'runtime_user') AND rolsuper) AS has_superuser \gset
\if :has_superuser
    DO $$ BEGIN RAISE EXCEPTION 'The maintenance user and the runtime user must not be superusers.'; END $$;
\endif

SELECT EXISTS (
    SELECT FROM pg_auth_members membership JOIN pg_roles runtime ON runtime.oid = membership.member
    WHERE runtime.rolname = :'runtime_user') AS is_member \gset
\if :is_member
    DO $$ BEGIN RAISE EXCEPTION 'The runtime user must not be a member of another role, whose rights it would have.'; END $$;
\endif

-- Any other encoding refuses some text, such as an accented letter, only when a player saves it.
SELECT EXISTS (
    SELECT FROM pg_database WHERE datname = :'database' AND pg_encoding_to_char(encoding) <> 'UTF8') AS has_other_encoding \gset
\if :has_other_encoding
    DO $$ BEGIN RAISE EXCEPTION 'The database exists, but its encoding is not UTF8. Use another name, or make it again.'; END $$;
\endif

-- Keeps the passwords below out of the server's log, whatever it is set to record.
SET log_statement = 'none';
SET log_min_duration_statement = -1;
SET log_min_error_statement = 'panic';

SELECT NOT EXISTS (SELECT FROM pg_roles WHERE rolname = :'maintenance_user') AS is_new \gset
\if :is_new
    CREATE ROLE :"maintenance_user";
\endif
ALTER ROLE :"maintenance_user" LOGIN;
SELECT :'maintenance_password' <> '' AS has_password, rolpassword IS NULL AS needs_password
FROM pg_authid WHERE rolname = :'maintenance_user' \gset
\if :has_password
    ALTER ROLE :"maintenance_user" PASSWORD :'maintenance_password';
\elif :needs_password
    \echo Password of the maintenance user, :maintenance_user
    SET ROLE :"maintenance_user";
    \password
    RESET ROLE;
\endif

SELECT NOT EXISTS (SELECT FROM pg_roles WHERE rolname = :'runtime_user') AS is_new \gset
\if :is_new
    CREATE ROLE :"runtime_user";
\endif
ALTER ROLE :"runtime_user" LOGIN NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS;
SELECT :'runtime_password' <> '' AS has_password, rolpassword IS NULL AS needs_password
FROM pg_authid WHERE rolname = :'runtime_user' \gset
\if :has_password
    ALTER ROLE :"runtime_user" PASSWORD :'runtime_password';
\elif :needs_password
    \echo Password of the runtime user, :runtime_user
    SET ROLE :"runtime_user";
    \password
    RESET ROLE;
\endif

SELECT NOT EXISTS (SELECT FROM pg_database WHERE datname = :'database') AS is_new \gset
\if :is_new
    -- PostgreSQL refuses UTF8 together with the locale of another encoding, so such a server's own locale is not used.
    SELECT pg_encoding_to_char(encoding) = 'UTF8' AS server_is_utf8 FROM pg_database WHERE datname = 'template0' \gset
    \if :server_is_utf8
        CREATE DATABASE :"database" OWNER :"maintenance_user" ENCODING 'UTF8' TEMPLATE template0;
    \else
        CREATE DATABASE :"database" OWNER :"maintenance_user" ENCODING 'UTF8' TEMPLATE template0
            LOCALE_PROVIDER builtin BUILTIN_LOCALE 'C.UTF-8' LOCALE 'C';
    \endif
\endif

\connect :"database"
\ir database-rights.sql

\echo The database :database is ready. Next, run the command db-apply with the maintenance user.
