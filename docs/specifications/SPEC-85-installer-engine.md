# SPEC-85: Installer engine

## Requirement

One shared engine installs, updates, repairs and uninstalls the product in the same way on every platform. The wizard of [SPEC-86](SPEC-86-installer-wizard.md) is its window. A command line runs the same engine without a window, for servers and automatic tests.

Requested by the user on 2027-01-01. The user chose an own installer over the WiX toolset the same day: WiX makes Windows installers only, and the installer must look and behave the same everywhere.

## Platforms

The five platforms of [SPEC-07](SPEC-07-cross-platform-support.md). On Linux: the Ubuntu and Debian versions listed there. Fedora comes later. On another distribution, or an older version of Windows or macOS than listed there, the engine stops before changing anything and names the supported ones. When the system's version and edition no longer gets security updates by default, as with Windows 10, Windows 11 24H2 Home and Pro, and macOS 14, it goes on after a warning. The end dates come with the installer, so this works offline. On another Linux distribution it also points to the archives of [SPEC-16](SPEC-16-ci-build-and-packaging.md).

## Typical set-ups

- **One computer with everything**: the default.
- **Game Master computers**: only the Management application, pointing to the main server. The main server's address is always the **web client host's** address, also when the backend is on another computer: the host forwards the API calls and serves the certificate page.
- **Web client and backend on separate computers**: supported, with the backend installed first (see below).

## Installing

- The engine first makes a plan, which the user sees and accepts, and then carries it out. Checks that can fail run before the first change: rights, disk space, ports, versions and reachable addresses. With Let's Encrypt, they include the internet connection and the DNS provider's credentials. With every kind of certificate, they include that each certificate will name its own program's address: the players' address for the web client host, and the backend's address for a backend that listens over HTTPS. They also read the dates of the certificates in use. When one has expired or is not valid yet, the engine shows its dates and the computer's date, since a wrong clock looks the same, and advises **Renew certificate**. The user can renew first or go on.
- When a step fails, the engine undoes the steps of this run and says what failed. It never removes data that existed before.
- A run can also be cut short by a power cut, a forced restart or a killed installer. The engine therefore writes each step in a journal on disk before it starts it, with the place of this run's backup once that backup is complete. Only administrators can read the journal, and it holds no secret.
- While a run changes the programs or the database, the services do not start with the computer, so a half-changed system never runs.
- When the engine finds an unfinished run at its start, it says so and offers to undo it with that run's backup. Until that is done it starts no other action and makes no new backup. Undoing can itself be cut short and begun again. The backup is kept until the run is finished or undone. The command line reports an unfinished run with its own exit code, and undoes it with an option. An installer older than the one of that run names the version to use instead.
- When undoing fails, the engine gives the reason, such as a full disk, names the folder of the backup, and lets the user put it right and try again. When it still fails, for example because the backup is damaged, it offers two ways out, each after a second confirmation: **Restore** from another backup, which first puts the programs of one version in place, or uninstalling the programs and keeping the data. Both first set aside the present data and the run's backup, and never delete them. When the database does not answer, the files of the product's own PostgreSQL server are copied instead. When a server that was already there does not answer, the engine says what it could not save, and asks. Either way out ends the unfinished run.
- A run that starts services ends with a check that the system works, described under Checking the result. When it fails, the step has failed and the run is undone, with the reason from the program's log. **Back up** and **Repair** are not undone: they keep their result and report the reason.
- Each installation leaves a record of its applications, versions, folders, services, users, firewall rules and certificates. Detection, updates and uninstalling use this record.
- It installs, as chosen: PostgreSQL ([SPEC-84](SPEC-84-bundled-postgresql.md)), the backend, the web client host and the Management application.
- The backend and the web client host run as services that start with the computer: a Windows service, a systemd unit or a launchd job. The backend, the web client host and the product's own PostgreSQL server each run as a limited user of their own, never as an administrator. Each of these users has rights only to its own data and its own certificate key. The web client host is the program every player reaches, so a fault in it must not open the backend's settings, media or key.
- After a restart of the computer everything comes back by itself. The backend's service starts after the product's own PostgreSQL service where the system can express that, and the backend waits for the database in any case ([SPEC-80](SPEC-80-production-schema-changes.md)). A service that stops unexpectedly is started again by the system, with a growing delay where the system offers one.
- A server that goes to sleep cuts every player off, and neither a service nor players' requests keep a computer awake. Where the system tells, the engine reads after how long the computer sleeps, on mains power and on battery, and what closing a laptop's lid does. The plan and the last page warn when it can sleep, and say how to change that. The engine changes none of these settings itself. Where it cannot read them, it gives the same advice without the warning. The advice always includes mains power and an open lid.
- Programs, settings and data live in separate folders, as [SPEC-18](SPEC-18-self-hosted-deployment.md) says.
- It runs the database program of [SPEC-80](SPEC-80-production-schema-changes.md) with `apply`, gives it the password of the maintenance user on its standard input, and the backend runs in `Manual` mode.
- It creates the first administrator account. The account name and password reach the backend through a private channel, never through the command line or a file. The backend's `--bootstrap-admin` needs a console today, so this row adds that channel.

## Checking the result

A started service can still be waiting for its database, so the last step of a run asks the programs themselves. They must answer within a time limit, which is found by trial and recorded in this file.

- **Backend**: `/api/v1/about` gives the expected version, and `/health/ready` gives one of three results in its body. Its HTTP status alone is not enough, because `Degraded` answers 200 too.
  - `Healthy` passes.
  - `Unhealthy`, or no answer, fails.
  - `Degraded` passes and does not undo the run, because a parked document is repaired while the fixed backend runs ([SPEC-24](SPEC-24-event-store-runtime.md)). The last page and the command line name the checks concerned, say whether they were already degraded before the run, and give the next step.
- **Database rights**: readiness only reads. The engine therefore also checks that the runtime user has the rights recorded in [SPEC-80](SPEC-80-production-schema-changes.md) on every table, sequence and function of the product. A missing one fails the check and is named.
- **Web client host**: it serves its start page, and reaches the backend through `/api`. The second half is left out when the user chose to go on without reaching a backend on another computer.
- **Addresses**: the engine connects to this computer itself, so the venue's DNS is not needed. It checks the web client host's certificate against the players' address. A backend that listens over HTTPS is checked against the backend's own address. With both on one computer, the backend is asked over plain HTTP on `localhost`.
- **Expired certificate**: a certificate that was already out of date before the run, and that the run did not replace, does not fail the check. The engine goes on with the rest of the check for that one certificate, and the last page says that players cannot connect until it is renewed. Any other fault of a certificate fails the check.

## Passwords

- The running backend's connection string is in its settings file, readable only by the backend's user and administrators.
- The maintenance and superuser passwords, and the DNS credentials for Let's Encrypt, are in a separate file that only administrators (Windows) or root (Linux, macOS) can read. None of the services' users can read it. They are not kept in environment variables or the Windows registry, which more programs can read.
- The private key of a server certificate can be read only by administrators and the user of the service that needs it, as SPEC-23 says. The daily renewal keeps those rights.
- No password appears in the log, the plan or the installation record.
- No secret is ever a program argument, neither of the engine's own command line nor of a program or script it starts. The command line takes secrets from a hidden question, from standard input, or from a file only administrators can read, and refuses a file that others can read.

## Addresses

- When it installs the backend or the web client host, the engine lists the computer's LAN addresses and suggests one. The user confirms or types another, because VPNs, Docker and second network cards add addresses of their own.
- When the router gave the chosen address automatically, the plan and the last page say that it can change after a restart, and what then stops working. They advise reserving it in the router or setting a fixed one. The same is said for the IP address of a separate web client computer.
- On one computer the web client host reaches the backend through `localhost`. The LAN address, or the DNS name chosen instead, is used for the certificate and for the address shown to players.
- With Let's Encrypt, the players' address is always the domain name of the certificate, and it replaces an address chosen before. The LAN address is then only what the venue's DNS must return for that name. When the name does not lead there yet, the engine warns and goes on, because that DNS may exist only at the venue. With the backend on a separate computer, the backend's address is the domain name of its own certificate in the same way.
- Without the backend on the same computer, the engine asks for the address it needs: the main server's for a computer with only the Management application, the backend's for a computer with the web client. It checks that the address answers and that its version matches, and writes it in the settings. With a venue certificate, the trust step under Certificates comes before this check.
- The Management application on a computer that has other applications too gets its address without a question:
  - with the backend and the web client: the backend on `localhost`;
  - with the backend alone: the backend's own HTTPS address, the one its certificate names, so that it works before the web client is installed. `localhost` does not work there, because the certificate does not name it. The engine writes the new address when the backend's address or port changes;
  - with the web client alone: the address players use.
- **Change address** is a separate action, for a venue with other addresses. It updates the settings, and issues a new server certificate when the present one does not name the new address. The root certificate stays, so devices keep their trust.
- The browser keeps a device's registration for one host name or IP address. When the players' address becomes another one, through **Change address** or a change of certificates, every device must register again. The plan says so before the user accepts it, and the last page says it again. The old registrations stay until an administrator removes them in the Management application, and a name is free again only then. A new port alone does not touch the registrations.
- The engine therefore recommends a DNS name below the venue's ending (SPEC-23) as the players' address when the venue's DNS can resolve it. Such a name stays the same when the IP address changes, and so do the registrations.
- The backend's computer decides the game day by its time zone ([SPEC-43](SPEC-43-network-sign-in.md)). The plan for installing the backend and for **Change address** shows the time zone and the local time, and asks the user to confirm that they are the venue's. When they are not, it says how to change them in the system, and that the backend must be restarted afterwards.
- **Renew certificate** is a separate action too. It can add addresses that are not in use yet, such as the next venue's, so the root's key need not travel there.
- **Set up or change certificates** is for an installation without certificates, and for changing between a venue certificate and Let's Encrypt (see Certificates).
- With a venue certificate, **Change address** first checks whether the present certificate, or one the user gives, was signed by the venue's root, is in date and names the new address. If so, it needs no key. Otherwise, and always when renewing, the engine asks for the location and password of the root's private key, which may be in offline storage, and checks them before the first change. Without the key it stops, never makes a new root by itself, and names the choice to replace the root described under Certificates.
- With Let's Encrypt there is no root key. **Renew certificate** runs the renewal script of SPEC-23. **Change address** keeps the certificate and the players' address, which stays the domain name. It asks only for the new LAN address, updates the settings that hold it, and reminds the user to point the venue's DNS name at it. Another domain name needs another certificate, so it goes through **Set up or change certificates**.
- The Management application keeps its settings per user, and a saved address would hide a new one. The engine therefore writes the address in a settings file for the whole computer, which only administrators can change, with a new random identifier at each change. At its start, the application takes that address when the identifier differs from the last one this user's settings saw, saves both and says so. This also works after the product was uninstalled and installed again. An address the user types later is kept until the next change by the engine. This row adds that to the application.

## Ports

- The engine first tries the default ports of SPEC-81: 8443 and 8080 for the web client host, and 5080 for the backend. When one is taken, it names the program that holds it where the system tells, and suggests the next free one.
- The user can choose other ports, in the window and on the command line. For 443 and 80, the engine gives the service's user the right to open them where the system asks for it.
- The chosen ports go in the settings, the firewall rules, the installation record, the QR codes and the connection page of [SPEC-86](SPEC-86-installer-wizard.md).
- An update keeps the ports. **Change address** can change them, also when the address stays the same. Other computers then need a step too: see the table for separate computers. The connection page is printed again when a port of the web client host changed, because its QR codes did.

## Certificates

- The engine runs the scripts of [SPEC-23](SPEC-23-venue-https-certificates.md) with the user's answers.
- With Let's Encrypt it also sets up a daily task that renews the certificate when it is due and the internet can be reached. Without internet the task ends quietly. Any other failure, such as refused DNS credentials, is recorded with its reason. Both reach administrators through the warning of SPEC-23. The DNS provider's credentials are kept in the administrators-only file described under Passwords. A venue certificate is not renewed by itself, because its root key may be offline.
- **Set up or change certificates** offers the same choices as a first installation and updates the settings, the firewall and the daily renewal task to match. A venue root that already exists is used again, with its key, unless the user chooses to replace it. When the chosen certificate cannot name the present players' address, the action asks for another one; with Let's Encrypt the domain name takes its place. The old certificate stays in use until the new one is ready. At the end the action says what changes for others: the address players use, the devices that must register again or trust a root, and the other computers that need a step.
- **Use an existing venue root** is a choice in a first installation and under that action, for a new computer that replaces a broken one. It asks for the root's public certificate, its key file and its password, and checks that they belong together and that the limits of the root allow the address. Devices that trust the root then need no new trust step.
- **Replace the venue root** is a choice under that action, for a key that is lost or stolen, a forgotten password, a root that runs out, or a name outside its limits. It needs no old key, and a second confirmation that says every device must trust the new root. It makes a new root and signs all server certificates with it. The old root is removed from this computer's trusted list, and the connection page shows the new fingerprints. The engine says that devices should remove the old root, and must when its key was stolen.
- Certificates can be left for later only when the web client and the backend are on one computer, because HTTPS between two computers needs them.
- The engine looks for the certificate page on ports 8080 and 80 of the main server. When neither answers, it asks for the page's address, which the connection page of [SPEC-86](SPEC-86-installer-wizard.md) shows.
- The engine adds the venue's root to the trusted list of every computer where it makes or imports it, so also with everything on one computer. Some browsers, mostly on Linux, keep a list of their own, which the engine does not change. The last page then shows the steps of [SPEC-82](SPEC-82-certificate-page.md) for this computer before the button that opens the web client.
- A computer with only the Management application must trust the main server's root certificate, in this order:
  1. the engine fetches the root certificate from the page of [SPEC-82](SPEC-82-certificate-page.md) and shows the fingerprint it works out from that certificate itself;
  2. the user confirms that it matches the one on the main server. The command line takes the expected fingerprint as an option, and stops when it differs or is missing;
  3. the engine uses that root, in memory only, to check the main server and its version over HTTPS;
  4. the root is added to the computer's trusted list when the accepted plan runs.
- With Let's Encrypt, or a root that is already trusted, these steps are skipped. Certificate checks are never turned off.

## Web client and backend on separate computers

The certificate page is part of the web client, so it cannot help the computer where the web client is being installed. A file carries the trust instead:

1. The backend is installed first. The engine asks for two things: the address players will use, which may be a DNS name, and the IP address from which the web client's computer reaches the backend. It looks the name up and suggests the result. The trusted proxy and the firewall rule always hold the IP address, never a name.
2. There it makes the venue's root, the backend's certificate and the web client's certificate. It adds the IP address of the web client's computer to the backend's `ForwardedHeaders:TrustedProxies`, and opens the backend's port for it.
3. It exports the file of SPEC-23, protected with a password the user chooses, and shows the backend's address to use.
4. On the web client's computer, the engine imports the file, trusts the root, checks the backend and its version, and sets up the web client host.

With Let's Encrypt the file is not needed, but the trusted proxy still is.

An engine changes only its own computer, so these actions take a step on each, the backend's computer first:

| What changes | On the backend's computer | Then on the web client's computer |
| --- | --- | --- |
| The web client's address | Update the trusted proxy and the firewall rule, sign the web client's new certificate, export a new file | Import the file |
| The backend's address | Sign the backend's new certificate | Update `Backend:BaseUrl`, and check that the backend answers |
| Both addresses | Both steps above, in one run | Import the file, update `Backend:BaseUrl`, and check that the backend answers |
| Only the web client's IP address, behind the same DNS name | Update the trusted proxy and the firewall rule | Nothing |
| The backend's port | Update the setting and the firewall rule | Update `Backend:BaseUrl`, and check that the backend answers |
| The web client's ports | Nothing | Update the settings and the firewall rule |
| The venue certificates are renewed | Sign both certificates, export a new file | Import the file |
| The venue root is replaced | Make the new root, sign both certificates, export a new file | Import the file, trust the new root, remove the old one, and check that the backend answers |
| From Let's Encrypt to a venue certificate | Make the root, or use the one that exists, sign both certificates, export a new file | Import the file, trust the root, update `Backend:BaseUrl`, and check that the backend answers |
| From a venue certificate to Let's Encrypt | Get the backend's certificate | Get the web client's certificate, update `Backend:BaseUrl`, and check that the backend answers |

When an address changes with Let's Encrypt, the certificates and the file are left out of these steps; the settings, the firewall rule and the DNS names still change. Each computer renews its own Let's Encrypt certificate. The root's private key never goes to the web client's computer.

Certificates that already name the new addresses are kept: nothing is signed and no file is exported or imported. The installation record on the backend's computer holds the names in both certificates, so the engine can tell.

At the end of the first step the engine names the step still to do on the other computer. Started on the web client's computer first, it says that the backend's computer comes first, except where the table gives that one nothing to do. When the web client's address, its HTTPS port or the root changed, **Change address** is run on the Game Master computers too. It includes trusting the root when it is new to them, also when the address stays the same. Once the new root is confirmed, it removes the previous one, named in the installation record, from the computer's trusted list. When the server has moved to Let's Encrypt, it offers to remove the old root.

## Firewall

- It opens the web client host's ports, and the backend's only when another computer must reach it directly. PostgreSQL's port is never opened.
- Windows: a rule for the product's programs and ports that also covers networks marked as public, since venue Wi-Fi often is. The plan says so.
- Linux: `ufw` or `firewalld` when one is active. macOS: the application firewall when it is on. With another firewall, the engine shows the ports to open.

## Updating

- The installer updates only what an installer set up. It does not take over an installation made from the archives, which has no installation record. When it meets the database of one, it changes nothing, says so, and points to the update steps for the archives.
- The engine finds installed applications and their versions. Applications older than the installer are all updated together: versions on one computer must not differ. The user chooses only which missing ones to add.
- It refuses to replace a newer version with an older one.
- Before the first change the engine checks whether the Management application is open for any user of the computer. If so, it asks to save the work and close it, and offers to check again. The command line stops with a clear message. Repairing and uninstalling do the same.
- It stops the services, backs up the database and the media folder, replaces the programs, runs `SciFiLarpNetwork.Database apply`, rebuilds the read models the release names ([SPEC-18](SPEC-18-self-hosted-deployment.md)) and starts the services. When this fails, it puts back the programs and the backup.
- Backups go in a `backups` folder of the data folder, which only administrators (Windows) or root (Linux, macOS) can read. The two newest update backups are kept, and older ones are removed only after a successful update. The check of the disk space counts the new backup. The plan and the last page show the folder.
- Settings and data are kept.
- With several computers, the backend's is updated first, then the web client's, then the Game Master computers. When the backend's update ends, the engine reminds the user of the others.
- Before it updates a computer without the backend, the engine reads the backend's version from its public `/api/v1/about`. When the backend is older than the installer, it stops and asks to update the backend first. When the backend cannot be reached, it warns and lets the user decide.
- Until all are updated, a computer with another version says so: the web client warns on its About page, and the Management application when it connects ([SPEC-83](SPEC-83-versions-and-release-workflow.md)).

## Backing up and restoring

- **Back up** saves the database and the media folder in a folder the user chooses, such as one on another disk. It uses the same steps as the backup of an update, and the product's own PostgreSQL tools, port and passwords. The user needs to know none of them. Such backups are never removed by the engine.
- **Back up** and **Restore** stop the web client host and the backend, so that the database and the media files fit together. The plan says that players are cut off until the end, before the user accepts it. The services always start again, also after a failure. With the web client on another computer, only the backend stops, and players see "server not reachable" meanwhile.
- The engine reminds the user to keep a copy away from this computer, and says that a backup holds secret game content. It limits the rights of the files where the disk allows it, and says so when it does not.
- **Restore** puts such a backup, or one of an update, in place of the present data, after a second confirmation. It first backs up the present data. It also works on a new computer after a fresh installation, which keeps its own PostgreSQL passwords, settings and certificates.
- **Restore** also brings back the administrator accounts of the backup, and removes the present ones, such as the one just made by a fresh installation. The confirmation and the last page say so. At the end the engine offers to recover an account whose password is forgotten. It uses the backend's `--recover-admin` through the private channel described under Installing.
- A backup names the version that made it. One of a newer version is refused. For one of an older version, the data steps of Updating follow.
- The venue's root key and its password are not in the backup. The engine says so, and points to the steps of SPEC-23 for keeping them. On a new computer, **Use an existing venue root** brings them back.

## Repairing

- **Repair** puts back what the installation record lists and is missing or changed: programs, services, scheduled tasks, firewall rules and file rights. On the product's own PostgreSQL server it also gives the two users the rights of [SPEC-80](SPEC-80-production-schema-changes.md) again.
- It works with the installer of the installed version. With a newer installer the action is an update, and with an older one it is refused.
- It never changes the database's content, media, settings or certificates. When one of these is missing, it says which. For the database and the media it points to **Restore**, and for the others to the steps of SPEC-18 and SPEC-23.

## Uninstalling

- It is offered by the installer itself and in the system's usual place: the list of installed apps on Windows, and a documented command or program on Linux and macOS.
- The user chooses which applications to remove. Services, scheduled tasks, firewall rules and programs are removed with them.
- The database, media, settings, backups and certificates stay unless the user ticks their removal and confirms it a second time.
- What a later installation needs to use the kept things stays with them, and is removed with them: the administrators-only password file, and the parts of the installation record about the PostgreSQL server, the database, the folders and the certificates. The engine says where they are.
- A later installation finds that record, checks that the database answers with the kept passwords, and offers to use it again. It then makes no new database, users or administrator account, and runs `SciFiLarpNetwork.Database apply`. It refuses a database last used by a newer version. When an older version used it last, the data steps of Updating apply: back up the database and the media folder, run `SciFiLarpNetwork.Database apply`, rebuild the read models the releases name, and put the backup back on failure.
- The product's own PostgreSQL server is removed only together with the database. A server that was already there is never removed, and the product's database on it only on request.
- To remove that database, the engine asks for the server's administrator login again, uses it once, and removes the product's two users as well. Without that login it can remove only the database. It then says that the two users remain, and keeps their passwords and their part of the installation record, so a later installation can use them again.
- It offers to remove the root certificate from the computer's trusted list.

## Order of the work

This row can take several pull requests. Each one leaves an engine that works and is tested on every platform, and the row is ticked in the last one:

1. installing, updating and uninstalling everything on one computer, and the computer with only the Management application, with a new venue certificate or none;
2. Let's Encrypt, **Renew certificate**, **Change address** and **Set up or change certificates** on one computer;
3. the web client and the backend on separate computers, with all their steps;
4. backing up, restoring and repairing.

## Acceptance criteria

- Each set-up above installs, updates and uninstalls on every supported platform with no internet access.
- After installing everything on one computer, the web client opens from another computer after the steps of SPEC-82, with nothing else to configure.
- With the web client on its own computer, players behind it have separate rate limits, and API calls work without any setting made by hand.
- With a venue certificate, changing to an address the certificate does not name, without the root's key, changes nothing and says what is missing. Changing to one it already names works without the key.
- After **Change address**, the Management application uses the new address for every user of the computer, also for those who had saved another one.
- A failure at any step leaves the computer as it was before the run.
- After a run that was cut short, the next start of the engine brings the computer back to what it was before that run.
- After a restart of the computer, the web client works again with nobody touching the server.
- A run reports success only when the backend and the web client answer.
- After installing everything on one computer, the button on the last page opens the web client there without a browser warning, on some Linux browsers after the steps shown beside it.
- An undo that cannot succeed still leaves a way to a working server, and no data is deleted on that way.
- The web client host's user cannot read the backend's settings, media or certificate key, or PostgreSQL's data.
- Installing twice changes nothing the second time.
- The command line can do everything the window can, and reports success or failure with its exit code.
- Uninstalling with the default choices keeps all data, and a later installation finds and uses it.
- An operator without the root's key can replace the root from the installer, and devices that trust the new root then connect.
- An ordinary user of the computer cannot read a backup or the private key of a certificate, and the services still serve HTTPS after a renewal.
- A backup of an installed system can be restored on the same computer and on a new one, with every picture and video in its place.
- Repair brings back a deleted service, program file and firewall rule, and leaves the data unchanged.
- An installation that left certificates for later can set them up afterwards, and other computers can then connect.
- Renewing with the web client on its own computer renews both certificates, and the root's key stays off the web client's computer.

## Verification

- Unit tests cover the plan for every set-up, update and removal.
- Tests cover a wrong and a missing fingerprint, a missing root key, and importing a file with a wrong password.
- The set-up with separate computers is tried with two machines or containers on one network, where each certificate names only its own computer's address: installing, updating in both orders, changing the address and the port of each, a new IP address behind the same DNS name, renewing both certificates, and starting on the wrong computer. A third one with only the Management application installs and changes its address through the web client host. The Management application is also installed on each of the two: on the backend's computer an administrator signs in before the web client is installed, and again after the backend's address and port have changed.
- Tests cover each default port taken, and chosen ports in every place that uses them.
- A test changes the address with a registered device: with a new IP address it must register again, and with the same DNS name it stays registered.
- A test kills the engine while it replaces the programs, during `SciFiLarpNetwork.Database apply` and during a restore, restarts the computer, and recovers each time with the data of before. It also kills the engine while it undoes such a run. Others undo with a damaged backup and with a full disk, and use each way out.
- Tests update to a backend that starts but cannot use its database fully: once its user lacks a right to write, and once every right on a table that does not belong to the event store. Each run fails, names the right, and the old version works again.
- A test updates a database with a parked document. The run succeeds and reports the degraded check.
- Tests update and restore an installation whose certificate has expired. Both succeed and say that it must be renewed.
- Each system is left idle for longer than its sleep time after following the advice, and another computer then connects.
- A test restarts a computer with everything installed, one starts PostgreSQL after the backend, and one kills each service and finds it running again.
- A test updates, repairs and uninstalls with the Management application open.
- Tests cover a computer set to UTC, whose time zone the plan shows, and Let's Encrypt without internet and with wrong credentials, which change nothing.
- A test chooses an IP address for the players first and Let's Encrypt afterwards. The settings, the QR code, the connection page and the address for the Game Master computers then all hold the domain name, also after **Change address**.
- Tests cover a system version that is not supported, one without security updates, and an address given automatically.
- A test makes a Let's Encrypt renewal fail, and finds its reason in the Management application.
- Tests cover changing the address with a certificate prepared for it, on one computer and on two.
- A test connects once with the Management application, runs **Change address**, and starts the application again as the same user and as another one. It is repeated after uninstalling with the settings and installing with another address.
- Tests cover replacing a root whose key is lost, on one computer and on two. Afterwards a computer with only the Management application, once **Change address** has run there, refuses a certificate signed by the old root.
- A test reads the arguments of every program the engine and the scripts start, and finds no secret in them.
- A test uninstalls one version with the default choices, installs a newer one whose projection changed, and checks the values. It also makes a step fail, and checks that the kept data is as before.
- An update from an older database whose projection has changed shows the right values afterwards.
- A test removes the database from a server that was already there, with and without its administrator login, and installs again.
- Renewing with Let's Encrypt is tried against its staging service.
- A test uninstalls with the default choices, installs again and runs `SciFiLarpNetwork.Database apply` on the kept database, with the product's own PostgreSQL server and with one that was already there.
- Changing from a venue certificate to Let's Encrypt and back is tried, also against the staging service.
- A test backs up an installed system, restores it into a fresh installation, and compares the data. It is repeated with a backup of an older version and with one of a newer version. It signs in with an account of the backup, and recovers one. With the venue root brought over and the same address, a client that trusts the root connects without a new trust step.
- A test makes a backup and a restore fail, and finds the services running again and the data as before.
- CI runs install, update, back up, restore, repair and uninstall with the command line on a runner of each platform, and on each Linux distribution version of SPEC-07 (a virtual machine, or a container with systemd), and a forced failure at each step on at least one.
- Firewall, service and file rights, those of the backups and private keys among them, are checked on the real system, not only in the plan. The check reads the backend's files and PostgreSQL's data as the web client host's user, and is refused.
