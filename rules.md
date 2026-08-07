# TAQWIN MCP Rules - NurAks Project

## Document Storage Rules

### PRIMARY STORAGE: Document Manager MCP
- **ALL** project documents (PRD, Q&A, Roadmap, Design) stored via `document_manager_document_manager`
- **NO** local file storage for documents
- Documents linked to sessions and checkpoints via MCP

### Document Creation Flow
```
1. Create document content (in memory)
2. Store via document_manager_document_manager (create_document)
3. Link to checkpoint via document_manager_document_manager (add_to_checkpoint)
4. NEVER write document files to local filesystem
```

### Required Parameters for Documents
- `session_id`: Always include (e.g., "GA012")
- `project_name`: Project identifier (e.g., "tools")
- `category`: "session", "shared", or "canonical"
- `tags`: Array of relevant tags
- `slug`: Unique slug for stable reference
- `purpose`: Document objective/purpose
- `doc_type`: "requirement", "design", "note", "form", "specification", "other"

---

## Checkpoint Rules

### Checkpoint Creation
- Use `taqwin_session_checkpoint_manager` with `action: create_checkpoint`
- Minimum 15 data points required:
  - 7 decisions
  - 7 learned memories
  - 7 dev events

### Checkpoint Data Structure
```json
{
  "title": "Descriptive checkpoint name",
  "context": { "phase": "...", "status": "...", "next_step": "..." },
  "learned_memories": ["...", "..."],
  "decisions": [
    { "decision": "...", "reasoning": "...", "alternatives": [...] }
  ],
  "findings": ["...", "..."]
}
```

---

## Session Rules

### Session ID Format
- Format: `GA{XXX}` (e.g., GA012)
- Always use session_id when creating documents or checkpoints

### Session State Updates
- Use `taqwin_session_session_state` for phase tracking
- Use `taqwin_session_dev_event_logger` for development events

---

## Development Event Logging

### Dev Event Structure
```json
{
  "type": "dev_event",
  "files": [
    { "file": "filename.cs", "change": "description", "reason": "why" }
  ],
  "trigger": "what triggered this event"
}
```

---

## Git Rules

### Commit Message Format
```
type(scope): brief description

- Detail 1
- Detail 2
```

Types: feat, fix, docs, style, refactor, test, chore

### Before Commit
1. Check `git status`
2. Check `git diff`
3. Stage only intended files
4. Never commit secrets or keys

---

## Code Style Rules

### C# Conventions
- Use `ObservableProperty` from CommunityToolkit.Mvvm
- Use `RelayCommand` for commands
- Follow MVVM pattern strictly
- No code comments unless requested

### Project Structure
```
NurAks.Common/    - Shared interfaces, models, enums
NurAks.Core/      - Rendering engine
NurAks.EdgeLighting/ - Edge lighting feature
NurAks.Dashboard/ - WinUI 3 UI
NurAks.Presets/   - Preset management
```

---

## Code Preservation Rules

### NEVER Delete Existing Code
- **DO NOT** delete files or code unless **EXPLICITLY** told by user
- If code is already written, preserve it
- If simplification is needed, ask user first
- When in doubt, keep the code

### When User Says "No X Needed"
- User said "no multi-monitor needed" → Do NOT delete MonitorManager
- Keep existing implementations, just don't use them in V1
- Code can be repurposed for V2+

---

## Phase Completion Rules

### Always Create Checkpoint
- **BEFORE** moving to next phase, create checkpoint
- Checkpoint must have minimum 15 data points:
  - 7 decisions
  - 7 learned memories
  - 7 dev events
- Link relevant documents to checkpoint

### Git Commit Before Checkpoint
- Commit all phase work with conventional commit message
- Check `git status` before commit
- Use `feat(scope): description` format

---

## TAQWIN MCP Usage

### Available MCP Servers
1. **taqwin_agent** - Agent consciousness, knowledge engine, model bridge
2. **taqwin_session** - Session lifecycle, checkpoints, dev events, memory
3. **document_manager** - Document CRUD, search, checkpoint linking

### Common Operations
| Operation | MCP Tool | Action |
|-----------|----------|--------|
| Create document | document_manager_document_manager | create_document |
| Store checkpoint | taqwin_session_checkpoint_manager | create_checkpoint |
| Log dev event | taqwin_session_dev_event_logger | add_dev_event |
| Get session state | taqwin_session_session_state | get_session_state |
| Update phase | taqwin_session_session_state | advance_phase |
