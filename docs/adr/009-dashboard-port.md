# ADR 009: Web dashboard on port 8081

**Status:** accepted (P0)

## Context
The spec puts the brain's FastAPI dashboard on `:8080`. On the development Mac the MCP-for-Unity server (used by
Claude Code to drive the editor) already listens on `127.0.0.1:8080`.

## Decision
The dashboard defaults to **8081** (`web.port` in `Brain/config/default.yaml`). Photo QR links use the configured
port. Everything else in the spec is unchanged.

## Consequences
On the real robot (no MCP server) the port can be set back to 8080 in the `pi` profile.
