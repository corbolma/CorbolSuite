[Italiano](Assistente-IA) · **English**

# AI assistant

The **AI assistant** button (at the top of the window, or from the menu of the icon next to the clock) opens the assistant settings that apply to **every Corbol app that follows them**: service, keys, models and personal data. They are saved in `%APPDATA%\Corbol\ai.txt`, with keys encrypted with Windows DPAPI.

They are the same settings every app shows in its own settings with the **Same settings in all Corbol apps** box: changing them here or in an app is the same.

## Service
| Service | What you need |
|---|---|
| **Claude Code** | the Claude subscription, no key: [Claude Code](https://claude.com/claude-code) installed and linked to your account. Choose the model and the account; you can **allow searching and reading websites** |
| **Claude** | an Anthropic API key; model and effort (low, medium, high) |
| **OpenAI-compatible** | Mistral, OpenAI, Groq, OpenRouter, Ollama, LM Studio... or an address typed by hand; key and model |
| **Local assistant on this PC** | free, data stays here. The model is chosen and downloaded in each app's settings; files downloaded by one app serve the others too. CorbolMusic has no local assistant |

**Test connection** checks the chosen service (the local assistant is tested from an app's settings).

## Personal data
Towards online services:
- **Hide them from online services** (recommended): PC and user name, emails, phone numbers, IBANs, tax codes and keys leave as placeholders and come back real only on this PC
- **Hide everything, also home IPs and file names**
- **Do not hide them**

**Private words**: your own words, separated by `;` (for example customer names), which also leave as placeholders.

**Files, programs and devices only to the local assistant**: the apps' agents (for example CorbolPrompt's) do not send file contents, the list of programs or network devices to online services.

## Apps that follow these settings
Below is the list of installed apps that have the assistant, each with its own box:
- ticked: **follows the shared settings**
- unticked: **uses its own settings**

A box can only be changed while the app is **closed**; while it is open, change it from its settings. CorbolSup set up by IT support with `CorbolSup.ini` always uses its own.

## Memory (all Corbol apps)
*Since 0.4.1.* In the assistant settings the box **Remember the answers and reuse them without asking the AI again** turns the memory on or off. There is one switch for all the apps and services, and it is on at first.

For now only **CorbolPrompt**'s Lisp tab uses it, with `(know "question")`: CorbolSuite neither saves nor reuses answers. The answers stay on this PC, in readable files (`%LOCALAPPDATA%\Corbol\brain`); recognized passwords and keys are not saved. Turning it off deletes nothing. See [the memory](https://github.com/corbolma/CorbolPrompt/wiki/Lisp-guide#the-memory) in CorbolPrompt's wiki.
