# 2026 Sitecore Hackathon Submission - AI-Agnostic Execution Pipeline

## Project Purpose
The **AI-Agnostic Execution Pipeline** is a high-performance, privacy-first translation and data synchronization engine for Sitecore XP and XM. 

In a world where content velocity and data privacy are at odds, this module provides a "choose your own adventure" AI architecture. Organizations can leverage the power of **Google Gemini** for global cloud-scale translations or switch to **Ollama** for local, offline LLM inference—ensuring sensitive corporate data never leaves the server.

---

## Why This Wins (Strategic Value)
1. **Performance at Scale (Batching)**: Standard AI modules translate field-by-field, hitting API rate limits and slowing the CMS. Our solution uses **JSON-based Batching**, sending all item fields in a single request, reducing API overhead by up to 90%.
2. **Visual Parity**: It doesn't just translate text; it synchronizes images, links, and layout fields across languages. This ensures that a page in Arabic looks identically premium to its English counterpart without manual work.
3. **Privacy Governance**: Built-in support for Local LLMs (Ollama) means industries like Banking, Healthcare, and Defense can use AI translation without violating data sovereignty laws.
4. **Developer-First Observability**: Dedicated, consolidated AI logging (`Sitecore.AI.log`) provides full transparency into LLM transactions without cluttering the main system logs.

---

## Architectural Overview
The pipeline intercepts Sitecore Kernel events (`item:saving` and `item:versionAdded`) to trigger professional-grade translations.

```mermaid
graph TD
    A[Sitecore Item Event] --> B{EnableAISync?}
    B -- Yes --> C[Aggregate Fields]
    C --> D[Batch Translation Request]
    D --> E{Mode?}
    E -- Cloud --> F[Google Gemini API]
    E -- Local --> G[Ollama / translategemma]
    F --> H[JSON Response]
    G --> H
    H --> I[Apply Translations & Visual Parity]
    I --> J[Log to Sitecore.AI.log]
```

---

## Features
- **Batch Translation**: Process 10+ fields in a single AI request.
- **Dual Inference Modes**: Seamlessly toggle between Cloud (Gemini) and Local (Ollama) via configuration.
- **Automatic Language Discovery**: No mapping required; the module scans Sitecore's `LanguageManager`.
- **Intrinsic Field Identification**: Intelligently identifies translatable text types (HTML, Rich Text, etc.) while directly copying binary data (Images).

---

## Setup & Installation

### 1. Prerequisites
- Sitecore XP/XM 10.1+ (Tested on 10.4.1)
- Sitecore CLI 6.x
- (Optional) Ollama installed locally for Local Mode.
- (Optional) Google Gemini API Key for Cloud Mode.

### 2. Installation Steps
1. **Clone the Repository**: Place the source files in your solution folder.
2. **Build the Solution**: Open `Sitecore.AI.sln` and build.
3. **Deploy Config & DLLs**:
    - Copy `Foundation.AI.config` and `Feature.Translation.config` to your `App_Config/Include` directory.
    - Deploy the compiled DLLs to the `bin` folder.
4. **Push Serialization**:
    - Navigate to `src/tools/CLI`.
    - Run `dotnet sitecore login` to authenticate.
    - Run `dotnet sitecore ser push` to deploy the templates and base items.

### 3. Configure Translation Mode
Open `App_Config/Include/Foundation/Foundation.AI.config`:

#### Cloud Mode (Google Gemini)
1. Set `AI.Translation.Mode` to `Cloud`.
2. Generate an API Key at [Google AI Studio](https://aistudio.google.com/).
3. Paste the key in `AI.Translation.GeminiKey`.
4. (Optional) Tweak the `AI.Translation.GeminiModel` (Default: `gemini-flash-latest`).

#### Local Mode (Ollama)
1. Set `AI.Translation.Mode` to `Local`.
2. Install Ollama and pull the recommended model: `ollama pull translategemma:4b`.
3. The module will automatically communicate with `http://localhost:11434`.

---

## Usage Instructions
1. **Enable Sync**: On any content item inheriting from `__AI Syncable`, check the **Enable AI Sync** checkbox.
2. **Edit Content**: Modify your primary version (e.g., English).
3. **Auto-Translate**: 
    - **On Save**: Every time you save the English item, registered languages are updated.
    - **On Version Added**: Adding a new language version automatically translates the source content.
4. **Monitor**: Check `App_Data/logs/Sitecore.AI.log.{date}.txt` to see the AI batches and JSON results.

---

## Video Demonstration
[![AI-Agnostic Execution Pipeline Demo](https://img.youtube.com/vi/5uZx7a4y07g/0.jpg)](https://youtu.be/5uZx7a4y07g)

---

## The Team
**Member**: Amro Mustafa
**Team**: JustMe
Hackathon 2026 Submission
