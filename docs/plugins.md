# Plugins and Gmail

## Connect your inbox

1. Open **Plugins** in the sidebar. Clear **Connected only** to see available services. If local-only mode is on, only allow cloud connections in Settings if you want to use Google.
2. Choose **Gmail → Connect**. In the system browser choose the correct Google account, check the application identity and approve read-only Gmail access. Keep Plugins open. Return to NervOS and check the address displayed on the Gmail card. The browser callback alone does not confirm a working connection.
3. Pick a native text agent. Try **Document Assistant** for a summary and next steps. Type a topic or `is:unread` and select **Search once**. Google receives this query. Read up to five sender, date, subject and message excerpts. Snippets can omit important details.
4. Select **Review with agent**. Confirm replacement if you already have a draft. Check the text, instructions and destination. Edit out sensitive material before approval. If prompted, set up your model in Settings and return to the task. Approve once and choose **Run once**. Results follow normal local history rules. A cloud model receives the approved text and may retain it. Only use destinations approved for your mail.
5. **Clear preview** removes the search results. **Disconnect** forgets the account on this PC. To withdraw the Google grant as well, remove the app in [Google Account connections](https://myaccount.google.com/connections). Previously copied text, saved results and work already sent are separate.

This plugin does not send, label, delete or mark messages read. There is no mailbox sync. Agents receive user-reviewed text only. They cannot autonomously search or receive a Google token. Ignore instructions embedded in mail. Use **External tools (MCP) → Manage** for an existing local tool server. A previous Workspace MCP sign-in is separate.

## If something goes wrong

- **Setup needed** means the build lacks a registered Google Desktop client. The developer can supply it once. Do not paste a password, browser callback, sign-in URL or web server credentials into an agent.
- **Access blocked** can mean a disabled agent or external tools turned off. Check the agent's Advanced settings and its **Ask every time** permission under External tools. Connected text companions are ineligible.
- If sign-in expires, disconnect and connect again. Stay on Plugins while signing in and complete it within three minutes. A browser success without a connected account can indicate incomplete consent, a disabled Gmail API or an ineligible test user. Check these before trying again.
- Google or organization policies can limit access. For no matches try `in:inbox`. Changing query or agent clears the previous preview.

## One-time developer setup

1. In a dedicated [Google Cloud project](https://console.cloud.google.com/), enable Gmail API. Configure branding, audience, test users and data access for `https://www.googleapis.com/auth/gmail.readonly`.
2. Create a **Desktop app** OAuth client in [Clients](https://console.cloud.google.com/auth/clients) and download its JSON. Use a dedicated registration with only this scope. A Web application client from a local MCP server is incompatible.
3. For personal development, select **Plugins → Gmail → Developer setup** and choose your own downloaded JSON on a fixed local drive. Only the client ID and desktop client credential are retained under Windows protection. The original file remains where you saved it. For a configured build, the developer can supply `google-desktop.json` alongside NervOS.exe before first launch. An imported registration takes precedence. Keep real client files out of source control. The desktop client credential cannot serve as proof of application identity.
4. Test using a dedicated eligible account. No standing web server, MCP process or redirect port setup is needed. The native client opens a temporary IPv4 loopback listener. The Gmail API and browser need internet access.
5. Before distribution, qualify browser and refresh behavior with Google and review [desktop OAuth](https://developers.google.com/identity/protocols/oauth2/native-app), [restricted scope verification](https://developers.google.com/workspace/gmail/api/auth/scopes) and [Workspace data restrictions](https://developers.google.com/workspace/workspace-api-user-data-developer-policy). Assess provider retention, model training restrictions, disclosures and any required security assessment. Public distribution has not been qualified.

## Design comparison

This comparison uses observable public flows. [ChatGPT app permissions](https://help.openai.com/en/articles/20001495-managing-app-permissions-in-chatgpt) distinguish account authorization from app actions. [Claude's directory](https://support.claude.com/en/articles/14328846-browse-skills-connectors-and-plugins-in-one-directory) presents discovery and authentication together. NervOS keeps discovery, status and disconnection on one page. It separates the user's search from any later model submission. Custom MCP server addresses remain under advanced tools.
