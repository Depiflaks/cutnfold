# Project

- Mobile application built with Unity and C#.
- This is a prototype. Prefer simplicity over extensibility.
- Avoid overengineering.

## Architecture

- Follow the Document-View architecture.
- Document owns application state and business logic.
- View handles rendering and user input.
- View delegates state changes to Document.
- Document must not depend on View.

## Code Style

- Never add comments to code.
- Maximum method length: 40 lines.
- Maximum nesting depth: 3 levels.
- Prefer early returns.
- Use clear and descriptive names.

## Testing

- Do not write automated tests.
- Ensure the code compiles after changes.