# Implementation Planner Memory — icebreaker

Index of durable notes for planning `icebreaker` feature implementations. Keep entries one line.

- [Tech Stack & Conventions](stack.md) — chosen stack, directory layout, LLM/persistence seams for specs 001–014.
- [LLM Integration Pattern](llm.md) — Claude-via-Foundry client, prompted-JSON structured output, IGenerator seam + stub/fake DI, LlmRetry, model-choice decision (from FEAT-002 plan).
- [Conversation / Message layer](conversation.md) — Message entity, session completion, one-call reply+natural-end JSON, IReplyGenerator seam (from FEAT-005 plan).
