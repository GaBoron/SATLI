# SATLI Privacy Policy

Revised 2026-12-24. This policy accompanies the SATLI desktop app that includes it and applies to your use once you agree.

The developer and maintainer of SATLI uses the name GaBoron. For privacy questions, rights requests or complaints, email SATLI.support@proton.me. Please keep personal information out of public issues.

## 1. Scope and important points

This policy covers the standalone and Microsoft Store editions of the SATLI Windows desktop app. It explains what the app processes on your device, when it communicates with external services and what the developer may receive directly. Local features require no SATLI account.

Steam, Millennium, SATLI lite, browsers, app stores, download services and AI services operate independently. This policy describes how the desktop app interacts with them. Their own policies also apply. The separate development command-line tool does not display this screen. Check its arguments and target directories before running commands.

Once you agree, the app connects to the internet at startup by default. You can enable offline mode on the initial policy screen to start with local features. If you use optional features, AI translation can send multilingual text you have edited, and opening a prefilled feedback link may send information to GitHub before you submit a form.

## 2. Before and after consent

To display this policy, the app identifies its runtime environment, distribution channel and user data location, handles single-instance activation and reads local language, window and consent settings. Both policy texts are installed with the app. Reading them requires no website. The app does not start a game scan, catalog refresh, update check or AI request at this stage. A startup failure may produce a local error file. The installer, Windows and the app store handle their own installation and startup activities under their respective rules.

Read to the end, select the agreement box and choose “Agree and continue”. Declining or closing the window before confirmation exits the desktop app. Viewing, scrolling or switching languages alone does not indicate consent. Enabling offline mode here saves that preference locally. You can change it later in Settings. Leaving the option unchecked preserves existing settings. New installations default to online mode.

After confirmation, the app may migrate earlier data and records the policy revision and consent time in the current user’s app data folder. If it cannot save your choice, it will not open the main interface. A valid record normally avoids repeated prompts. Different Windows users, distribution channels or data locations may have separate records. A missing, damaged, withdrawn or outdated record triggers a new prompt.

Agreement does not authorize the developer to sign in to your accounts, send all your files to an AI service or publish your work. You configure or use optional features separately. Enabled features may run again at subsequent startups. This agreement does not replace a separate notice or consent where required by law.

## 3. Local scanning, editing and file operations

To identify games and translations, the app checks Steam locations, installation paths in the Windows registry, library manifests, local account configuration and achievement caches. It may read Steam IDs, account names, display names, recent account indicators, game names, App IDs, installation status, file paths and timestamps. A shared Steam installation may contain records for multiple accounts. Only process data you are authorized to access.

Previewing, importing, editing, installing and restoring files may involve achievement IDs, names, descriptions, languages, translations and version information in BIN, ZIP or JSON files. File digests help check integrity and identify changes. The app may autosave drafts and pending suggestions and maintain projects, installation records, revisions and backups. Scanning, editing and exporting do not automatically upload complete achievement files to the developer. Section 5 describes online lookups.

Exports go to the location you choose. Other programs or users may access files in synced folders, shared directories or network drives. Legacy BIN installation and restoration modify Steam caches. The app may check or close Steam to avoid write conflicts. Writing to protected locations may require a local helper process and a Windows elevation prompt.

## 4. SATLI lite and Millennium

The desktop app may check the plugin file, activation state, version and runtime heartbeat. It reads lists, status and snapshots through SATLI lite’s public local interface to display or edit translations. Reading a list or opening a draft does not submit a replacement. When Steam is closed, available information may reflect the last session.

After you confirm an action, the desktop app uses local files to pass game and variant identifiers, target language, achievement IDs, translations, source and request identifiers to the plugin. Original requests, status, receipts and copies of translations may remain on the device to track results and prevent duplicate imports. Stopping the wait, closing the desktop app or withdrawing consent may leave an already delivered request in place. The plugin may process it the next time Steam starts.

After you confirm component installation, the app may download missing Millennium and SATLI lite components from GitHub, verify them, close Steam and restart it. Save your game progress first. Verified packages may be cached locally for retries. Startup diagnostics may check running processes and crash log modification times without reading crash dump contents.

Removing the legacy display bridge or pausing or resuming Millennium requires separate confirmation and closing Steam. Removing the bridge moves its plugin files to the Recycle Bin and keeps translation snapshots and BIN backups. Pausing Millennium affects other plugins and themes in that installation. Checking the lite version in the desktop app does not replace the plugin. The plugin manages its own network use, updates and translation storage.

## 5. Automatic and manual connections, and offline mode

By default, online startup may refresh the community catalog, preload game lists, look up missing names and check for updates. GitHub, GitHub Raw, jsDelivr, StaticDelivr and other selected download sources may receive requests for indexes or files. Remote file paths may include a game’s App ID, a translation variant ID and a file name. If the preferred source fails, the app may try other configured sources.

The standalone edition checks GitHub for app updates. The Store edition checks Microsoft Store for package updates and may retrieve release notes from GitHub. With startup checks enabled, the app can query GitHub for a stable SATLI lite release at startup or when it detects a newly connected plugin version. It compares versions locally. Manual checks also make the relevant requests. App, plugin and community translation updates are separate. Disabling startup checks does not disable catalog refreshes or updates managed by the Store or plugin.

The app may query the Steam Store or SteamCMD.net by App ID to retrieve game names. Creating an online project may send an App ID and language to Steam Community and the Steam Store for public achievement and game information. If you enable Steam library integration or test that connection, the app sends your configured Steam ID and Web API key as HTTPS request parameters to Steam Web API. It extracts game identifiers and names from the returned library. No Steam sign-in password is required. Disabling library integration does not erase a saved key or stop public lookups by App ID.

Offline mode skips online catalog refreshes, name and library lookups and automatic desktop and lite update checks at startup. Uncached content may be unavailable. The desktop app restricts online AI requests, online project creation and initial component downloads. Cached content, local editing, backups, restoration and some local plugin interactions remain available.

Offline mode applies to specific desktop features. Manually testing the network, checking for desktop updates or opening external links may still access the internet. Changing settings may not stop requests already sent. Steam, plugins, browsers, system services and external command-line clients have their own network controls. For complete isolation, also control the device’s network connection.

## 6. Network recipients and international processing

Connection and content providers may receive IP addresses, request times, client names and versions, requested domains, paths, parameters and necessary authentication details. DNS services can see domain queries. Proxies may handle connection destinations and proxy credentials. Visibility depends on protocols, proxies and device settings. Browsers, stores, system components and external clients may use their own network configurations.

The installer may download runtimes from Microsoft. Release notes may appear in WebView2 and load images from HTTPS addresses included in the notes. Those sites may receive requests. Project, sponsorship, help and authorization links open in external applications, which may use existing sessions, cookies and browsing history.

Providers, upstream models or infrastructure may process data outside your country or region. Recipients depend on the feature, actual endpoint, account and service region. Check the provider, endpoint, privacy policy, retention and deletion procedures before use. The developer cannot specify a single storage location, retention period or model training policy for independent providers. Avoid sending content to a service whose terms you do not accept.

## 7. AI translation, sign-in and clipboard

Requesting a model list sends authentication and query details to the service without game content. The app may fetch this list automatically after subscription sign-in. A model test makes a real request using a built-in example. API keys are saved per service. Switching services does not automatically remove a previous key. Changing a custom endpoint or protocol requires you to supply the appropriate key again. Check that the endpoint is trustworthy and clear unused keys in the original service’s settings.

Translation requests are sent in batches and may include model and task parameters, instructions, game name, App ID, target language, achievement IDs and existing names and descriptions in every language present in the selected entries. This may include your edits and unpublished text. The app does not automatically attach complete BIN files or Steam credentials to translation requests. Check the text for personal information, confidential material and work you have no permission to share.

Requests go to the selected service or custom endpoint. Aggregators may forward content to upstream models. With web search enabled, providers may derive queries from context and call search services. After timeouts or compatibility errors, the client may retry with the same provider or adjust request options. Tests, retries, translation and search can consume quota or incur charges. Cancellation cannot recall content already sent or guarantee that charges will be waived.

For OpenAI subscription sign-in, your browser handles authorization and a loopback address on your device receives the callback. The app uses a random device identifier, client and account IDs, email address and tokens for account selection, model access and renewal. Sign-out attempts remote revocation and clears the relevant local tokens. Registration details such as account identifiers may remain. If offline or revocation fails, check and revoke access in the provider’s account settings. Signing out in SATLI does not sign you out of the browser or cancel a subscription.

GitHub Copilot mode passes prompts and relevant entries to a separate local client through standard input. That client may access external services with its own account and manages its network, plugins and session records independently. SATLI’s proxy settings do not automatically apply to that client.

Manual copying places prompts and related achievement text on the system clipboard. You choose whether to paste them into another application. Clipboard history, cross-device sync or software with clipboard access may retain copies. Responses and references may be saved locally for review. You decide whether to accept, install or submit translations.

## 8. Feedback, submissions and public disclosure

For reports, translation requests and contributions, the app may encode game names, App IDs, languages, variant IDs, change summaries, issue descriptions, notes and references in a GitHub link. Opening the link shares it with your browser. GitHub may receive those fields as the page loads. The link may remain in browsing history, synced records or service logs even if you never submit the form.

Preparing a contribution file or selecting it in File Explorer does not automatically upload it. Choosing an attachment on GitHub may transfer it before you submit the form. Public posts, account details and attachments may be indexed, copied or redistributed. Closing the page, deleting a local file or withdrawing consent cannot retrieve copies held by others.

Email feedback opens your email client. When you send a message, the developer and email services may receive your address, message and attachments. The developer uses these to handle questions, troubleshooting and privacy requests. Share only necessary information. Redact account details, paths, tokens and unrelated content first.

## 9. Storage, retention and safeguards

The standalone edition uses the SATLI folder under the current user’s %LOCALAPPDATA% by default. The Store edition uses its local app cache. After changing the data location, some settings, logs, consent records and credentials remain in the default folder. Plugin files, Steam backups, exports and data held by external services may reside elsewhere.

Settings, consent records, caches, projects, drafts, pending translations, installation history, backups and plugin requests are stored separately. They have no common automatic expiry date and may remain until replaced, migrated, cleared or deleted. Updating or uninstalling the app may leave copies behind. Recycle Bin contents can be restored. Browser data, synced copies, system backups and external records must be managed separately.

Windows current-user data protection is used for stored Steam Web API keys, AI API keys, proxy passwords and subscription credentials. Other data, including paths, Steam IDs, proxy usernames, service addresses, projects and logs, may be stored as ordinary files. Programs running under the same Windows account, people with appropriate privileges or compromised systems may still access data. Protect your account, directory permissions and exported files. Revoke or replace credentials with the provider if exposure is suspected.

The developer must retain support materials received only as long as needed to handle requests, resolve disputes and meet applicable obligations. Once those purposes end, the developer must delete or anonymize the materials. You can use the contact address in this policy to ask about the handling and retention of a particular request. Independent platforms apply their own retention rules.

## 10. Diagnostic logs

Standard activity logging is enabled by default with a 30-day retention period. You may disable it or choose 7, 30 or 90 days in Settings. The app clears expired activity logs on startup and when settings change. Scheduled cleanup does not run while the app is closed. Disabling logging does not immediately delete existing logs. You can clear them on the Logs page.

Standard logs record key actions, cancellations, update and connection results and error summaries. Detailed logs may include App IDs, game and file names, version numbers and counts. Session-only debug logs may include full paths, runtime details, command events, timings and stack traces. During debugging, SATLI reads the local SATLI-lite heartbeat for connection and hook status, processing counts for activity, cache and notifications, and error counts. It logs the first reading and changes only. These statistics contain no achievement text or player identifiers. Startup errors may be written separately and fall outside activity log retention settings.

Logs are designed to exclude passwords, keys, tokens, authorization links, sign-in email addresses, achievement and translation text, AI request and response bodies and prefilled form content. Paths, file names and third-party error messages may still indirectly identify a user. Enabling logging does not automatically send logs to the developer. Review them and remove sensitive details before sharing.

## 11. Your rights, withdrawal and deletion

You can inspect, copy, correct, supplement or delete local data, disable optional services, clear saved keys, sign out and ask how information is processed. First save any drafts, translations or recovery backups you need. Deleting installation records or backups may prevent restoration.

Under Settings → About → SATLI Privacy Policy, you can read this policy again or select “Withdraw consent”. Finish any ongoing operation first. Once you confirm withdrawal, the app invalidates the local consent record and exits. You must agree again before further use. Withdrawal does not automatically delete user files, cancel external subscriptions, uninstall plugins, restore Steam files or reverse requests already sent. Manage these separately as needed.

To exercise rights over information actually held by the developer, request restrictions or explanations, file a complaint or report a security incident, email SATLI.support@proton.me. Identify the feature, approximate time and request. The developer may ask for limited evidence of identity or a link to the request to prevent unauthorized disclosure. Never send passwords, complete keys or authorization tokens. The developer cannot remotely access or delete data on your device or act for independent providers. You may contact those services directly or complain to the appropriate authority under applicable law.

## 12. Minors and policy changes

Minors should read this policy and use the app with guardian guidance. Children under 14 should obtain guardian consent first. Avoid disclosing a minor’s identity or contact information in feedback, submissions or external model requests. Guardians who believe the developer has received a child’s information in error may contact the address above.

The developer will update this policy and its revision date when purposes, methods, data categories or other matters affecting your rights change materially. The desktop app will request consent again before applying the revised policy. Updating the app or switching the reading language alone does not invalidate consent to the same revision.
