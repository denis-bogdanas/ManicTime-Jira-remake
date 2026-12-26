# Fixes and features compared with the original plugin

"Tasks from Jira - reloaded" offers the basic functions of ManicTime's own Jira plugin, "Issues from Jira". On top of them it fixes 29 faults of the original and adds 3 features. Of these 32 entries, 5 are major, 10 are medium and 17 are minor.

This document covers what the plugin does today. The [README](README.md) names the functions of the original that this plugin does not have yet. Differences in names, texts and the icon are not listed.

## How to read this

Each section covers one area of the plugin and names the code that it describes, below `src/DenisB.TagPlugins.Jira`. Within a section the entries are ordered by severity. Each entry states what the original does and what this plugin does.

| Severity | Meaning |
|---|---|
| Major | The original loses or falsifies logged time, the entry is a security matter, or it is a main feature of this plugin |
| Medium | The original gives a wrong or confusing result |
| Minor | The entry is cosmetic, a matter of efficiency, or an edge case |

The severity is an estimate.

"The original" is version 2026.2.1.0 of "Issues from Jira" in ManicTime 2026.2.4.0, studied in November and December 2026. Later versions of the original were not compared.

An entry that ends its "Original" cell with "Not reproduced." describes behaviour that nobody triggered in a running ManicTime. Such a statement comes from a study of the original plugin.

This document uses four terms:

- A task is a Jira issue. The interface of the original says "issue".
- A tag entry is a stretch of time on ManicTime's tag timeline, with its tags and its note.
- A Jira tag is a tag that starts with `#` and the key of a task, such as `#ABC-123 Fix the login`.
- A push is one run of Save Work: it saves the tag entries of a range of days to Jira as worklogs.

## Plugin shell, build and logging

The plugin adds two features for the person who looks for the cause of a problem or drives the windows with a tool. The code is in `ActivityLog.cs` and in the views of the folders `Settings` and `SaveWork`.

### Minor

| Subject | Kind | Original | This plugin |
|---|---|---|---|
| Detailed log | Feature | The original holds a detailed log that nothing in the plugin can switch on. Not reproduced. | The settings window of a connection has the option "Write a detailed log". While the option is on for at least one connection, the plugin writes three kinds of lines to ManicTime's log: the JQL of every search, the method and the URL of every request, and what a push did with every row. No line holds a token. |
| Automation ids | Feature | The controls of the original's windows carry no automation ids, so a UI automation tool finds them only by their position. | The controls of the plugin's windows carry automation ids, such as `CancelButton` in the Save Work dialog and `TaskLink1` in the result window. |

## Jira Cloud connection and sign-in

The sign-in and the token refresh have eight fixes. Two of them are security matters of the sign-in, and four keep a connection from failing or from opening the browser during work in the background. The code is in the folder `OAuth`.

### Major

| Subject | Kind | Original | This plugin |
|---|---|---|---|
| Callback bound to its sign-in | Fix | The address of the sign-in page, which the browser shows, carries a fixed `state` value and no PKCE challenge. Not reproduced. | Every sign-in has a random `state` and a PKCE challenge of its own, with the method S256. The plugin exchanges the code only when the callback returns the same `state`, and Atlassian accepts the code only with the matching PKCE verifier. |
| Choice of the Jira site | Fix | When the account has access to several Jira sites, the original takes the first one without asking. Not reproduced. | The settings window lists the sites, and the user picks one. With one site the plugin takes that site without asking. |

### Medium

| Subject | Kind | Original | This plugin |
|---|---|---|---|
| Token refresh without the browser | Fix | When Atlassian refuses the refresh token, or none is stored, the original starts the sign-in in the browser wherever the request came from. From the 10-minute import it opens the browser with no ManicTime window, waits two minutes, fails, and repeats this about every 12 minutes. Not reproduced. | A refresh never opens the browser: the sign-in starts only from the settings window. After a refusal a request fails with a message that asks the user to connect again in the settings. An import writes the message to the log once, and a push shows it in its error dialog. The plugin keeps the stored tokens, and it sends no further token request until the user signs in again or ManicTime starts again. A refresh that fails for a temporary reason leaves the tokens as they are, and the next request tries again. |
| One refresh at a time | Fix | Two requests can refresh at the same time with the same refresh token, for example an import and a push. Atlassian replaces the refresh token with every refresh. Not reproduced. | The plugin runs one refresh per connection at a time, and a request that waited uses the new token. |
| New tokens saved at once | Fix | A refresh is three requests: the token request, the list of the sites and the account of the user. When the second or the third request fails, the original drops the new tokens and keeps the old refresh token. Every refresh also takes the site again from the first entry of the list. Not reproduced. | A refresh is the token request alone. The plugin saves the new tokens when that answer arrives, and it keeps the stored site and the stored account. |
| Settings window and newer tokens | Fix | The settings window works on the tokens that it had when it opened. On OK it stores them over tokens that a refresh saved in the meantime. Not reproduced. | For an existing connection the window reads the stored tokens whenever it needs them and keeps no copy. OK therefore never puts older tokens back. |

### Minor

| Subject | Kind | Original | This plugin |
|---|---|---|---|
| Second callback port | Fix | The original waits for the callback on one fixed port, 5070. When another program holds that port, the sign-in fails. Not reproduced. | The plugin tries port 5071, then port 5081, and listens on the first free one. When other programs hold both, the sign-in fails with a message that names the ports. |
| Callback listener | Fix | The original takes the first request of any kind on the callback port as the callback. After a request without a code, or with an error, it still sends the token request, and the user sees only the failure of that request. An account without access to a Jira site fails with an index error. Not reproduced. | Only a request with a code and the expected `state` completes the sign-in. A request with an error and the expected `state` ends the sign-in at once, and the browser page and the settings window show the error as plain text. The listener answers any other request with an error status and keeps waiting. An account without access to a Jira site gets a message that says so. |

## Settings window and issue import

The settings window and the import have six fixes. The medium one makes "All" mean all projects and all statuses, also those that Jira gains later. The code is in the folder `Settings` and in `TaskImport.cs`, `JiraTagSourceInstance.cs` and `IssueQuery.cs`.

### Medium

| Subject | Kind | Original | This plugin |
|---|---|---|---|
| "All" projects and statuses | Fix | The original stores "All" as the list of the projects or the statuses that exist when the user presses OK. It imports no task of a project or a status that is created later, until the user opens and saves the settings again. | The plugin stores "All" as all. The query of the import then names no project or no status, so Jira also returns the tasks of later projects and statuses. A switch of a row from All to Custom ticks every item that can be ticked, so the user unticks what is not wanted. |

### Minor

| Subject | Kind | Original | This plugin |
|---|---|---|---|
| Cap of the import | Fix | An import stops after 100 pages of tasks without a notice. Not reproduced. | The plugin keeps the cap of 100 pages, which is 10,000 tasks on Jira Cloud. When an import stops at the cap, the plugin writes a warning to ManicTime's log. The settings window shows a warning when the choices match more tasks than the cap. |
| Failed import in the log | Fix | A failed import on the 10-minute timer leaves no line in the log. Not reproduced. | The plugin writes every failed import to ManicTime's log as an error, whatever started the import. The tag list stays as it was, as in the original. |
| One import per connection | Fix | Two imports of one connection can run together, and the one that ends last sets the tag list. A save of the settings during an import starts no new import, so the tag list follows the old settings until the next import. Not reproduced. | The plugin runs one import per connection at a time. When an import ends and the settings have changed which tasks it asks for, the plugin imports once more. |
| Failed count | Fix | When the request for the number of tasks fails, OK does nothing and shows no message until the user changes a row. Not reproduced. | A failed count does not block OK. The row keeps the "Error" link that opens the error. |
| Sign-in to another site or account | Fix | After Edit and a sign-in to another site or as another account, the window keeps the projects, the statuses and the account of the old connection. The count for "Assigned to me" uses the old account. Not reproduced. | The window uses the new account at once and sets Projects and Task statuses to All. The stored choices of the old site would match nothing on the new one. |

## Save Work

Save Work has 15 fixes and one feature, and most of them follow from one rule. After a push, Jira holds for the pushed days exactly the worklogs that the tag entries of these days stand for. The code is in the folder `SaveWork`.

A worklog matches a tag entry when the task, the start, the duration and the note are identical. The push leaves a matched worklog as it is, creates a worklog for a tag entry without one, and deletes a worklog of the user that matches no tag entry.

The rule has four costs:

- A push deletes a worklog that the user entered in Jira by hand or with another tool, when it starts on a pushed day. The user edits time in ManicTime and pushes it, and never edits a worklog in Jira.
- A push from a ManicTime database that lacks the tag entries of the range deletes the user's worklogs of that range. This holds for a new installation and for a second computer.
- A changed tag entry gets a new worklog, because the push deletes the old one and creates another. The id of the worklog changes.
- A pushed day is the calendar day. The original applies ManicTime's setting for the hour at which a day starts when it reads the tag entries (not reproduced), and this plugin does not. With a day start of 04:00, a tag entry at 02:00 belongs to the push of its calendar date.

### Major

| Subject | Kind | Original | This plugin |
|---|---|---|---|
| Changed note | Fix | After the user changes the note of a tag entry, the next push keeps the old worklog and adds a second one. Jira then holds that time twice. | The old worklog matches no tag entry, so the push deletes it and creates a worklog with the new note. |
| Removed tag entry | Fix | After the user removes a tag entry, the next push leaves its worklog in Jira. | The push reads the worklogs of the user on the pushed days, on every task, and deletes each one that matches no tag entry. A push of days without a Jira tag deletes the user's worklogs of these days. |
| Cancel of a running push | Feature | A running push cannot be stopped: Cancel, Esc and the close button do nothing until it ends. Not reproduced. | Cancel, Esc and the close button stop a running push. The request in flight finishes, and the plugin sends no further one. The result window shows the rows that were processed, and the dialog stays open. A push sends the deletions of the whole range before its first create, so a cancelled push can leave days without their worklogs until the next push of these days. |

### Medium

| Subject | Kind | Original | This plugin |
|---|---|---|---|
| Delete rows in the result window | Fix | The original deletes worklogs without a row in the result window, so a deletion that fails shows nowhere. | The result window shows one Delete row per deleted worklog, with its day, task, duration and comment. A failed deletion shows Error in its row. |
| Task that Jira does not return | Fix | The original does not filter out a tag entry whose task Jira does not return, such as a deleted task or a task on which the user may not log work. The push sends the worklog and fails there. | Before its first write, the push gives such a tag entry a Skip row with the reason. It leaves the worklogs on that task as they are, because the tag entry still exists. |
| Plain error dialog | Fix | A Jira error on one worklog opens ManicTime's crash-report window, with a stack trace and the buttons "Send Error Report" and "Don't Send". | The Error link opens a plain dialog of the plugin. The dialog names the request and shows the status and the message of Jira as text that the user can copy. When Jira gave no answer, the dialog says so. |
| Task link in the result window | Fix | On a Jira Cloud connection, the link in the Issue column of the result window does nothing. | The plugin stores the URL of the site at the sign-in, and the link opens the task in the browser. |
| Reads before writes | Fix | A read that fails in the middle of a push stops the push with ManicTime's error window, and no result window reports the worklogs that the push has already written. A write that gets no answer from Jira, such as after a network failure, stops the push in the same way. Not reproduced. | A push finishes all its reads before its first write. A failed read stops the push with nothing written, and the error dialog names the request. A write that fails, with or without an answer, marks its row as failed, and the push goes on. |

### Minor

| Subject | Kind | Original | This plugin |
|---|---|---|---|
| "Last save on" | Fix | The original sets "Last save on" to the pushed range also when the push failed or found no Jira tag. | The plugin records the days from From to the last day before the first day that has a failed row or that a cancelled push did not finish. The field keeps its value when that day is the first day of the range. It also keeps its value when no row of the recorded days stands for a worklog that the push created, deleted or found in Jira. |
| Jira tags by the form of a task key | Fix | The original ignores a tag entry with two tags that start with `#`, or with a `#` tag without a `-`. It shows no row and no message for it. | Only a `#` tag with the form of a task key, such as `#ABC-123`, counts as a Jira tag. The plugin pushes a tag entry with one Jira tag, also when the entry carries another `#` tag such as `#urgent`. A tag entry with more than one Jira tag gets a Skip row with the reason, and the worklogs on these tasks stay as they are. |
| Split at midnight | Fix | The first part of a tag entry that crosses midnight ends at 23:59:59, so every day boundary loses one second. Not reproduced. | The plugin splits a tag entry exactly at midnight. Jira gets whole minutes, so the second shows only where it changes the rounding to the minute. |
| Tag entry that ends at midnight | Fix | A tag entry that ends exactly at midnight gets a second part of zero length on the next day. When that day is in the range, the original sends a one-minute worklog at 00:00 for the part. Not reproduced. | A part of zero length gives no worklog. |
| Worklogs of a task | Fix | The original reads the worklogs of a task with one request and without paging, so it sees only the first page that Jira returns, which holds 5000 worklogs. Not reproduced. | The plugin asks only for the worklogs of the pushed days and follows the paging to the last page. |
| Requests of a push | Fix | A push sends the key lookup once for all keys and once more for the tag entries of every project, tests the connection before most calls, and loads all tasks again when it ends. | A push sends one connection test and one key lookup, and it does not load the tasks again. The 10-minute import still runs. |
| Failed rows in the log | Fix | The original does not write a failed row of a push to the log, so the error shows only in the result window. | The plugin writes every failed row to ManicTime's log as an error, with the task, the day and the answer of Jira. |
| Project of a tag entry | Fix | The original finds the project of a tag entry by the project-name tag and compares it with regard to letter case. ManicTime can store that tag in another case, such as `test` for the project "Test", and the original then treats the entry as one of no project. Not reproduced. | The plugin takes the project from the task key, whatever the letter case. In this plugin the project decides only the order of the rows within a day. |
