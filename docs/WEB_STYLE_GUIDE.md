# Web App Style Guide

This guide defines the presentation and interaction standard for the DotPlanner Blazor Web App. It applies to Razor pages/components and their CSS. The current UI is mostly semantic HTML and does not yet include a stylesheet; treat this as the baseline for future visual work, not as a description of already implemented styling.

## Product Experience

- Make the hierarchy (`Organisation → Workspace → Project → Board`) visible and keep the user's current location clear.
- Favor a calm, information-dense project-management interface. Prioritize task names, status, ownership, and next actions over decoration.
- Use consistent page structure: one page-level heading, a short optional context line, the primary action near the relevant content, then the main content area.
- Prefer plain language and sentence case for labels, buttons, headings, and empty-state messages. Use the product terms `Organisation`, `Workspace`, `Project`, and `Task` consistently.
- Do not hide important content or access failures behind decorative UI. Explain what happened and provide a safe next step where possible.

## Visual Foundation

- Use a restrained neutral surface palette with one clear primary accent for navigation and primary actions. Reserve semantic colors for status/feedback; do not use color alone to communicate meaning.
- Define shared design tokens as CSS custom properties in the Web app's global stylesheet when visual implementation begins. Start with this palette and scale; adjust a token only when a real UI need requires it, and verify contrast for every foreground/background pairing:

  ```css
  :root {
      color-scheme: light;
      --dp-color-canvas: #f8fafc;
      --dp-color-surface: #ffffff;
      --dp-color-text: #0f172a;
      --dp-color-muted: #475569;
      --dp-color-border: #64748b;
      --dp-color-accent: #1d4ed8;
      --dp-color-accent-hover: #1e40af;
      --dp-color-focus: #1d4ed8;
      --dp-color-success: #166534;
      --dp-color-success-surface: #f0fdf4;
      --dp-color-warning: #854d0e;
      --dp-color-warning-surface: #fffbeb;
      --dp-color-danger: #b91c1c;
      --dp-color-danger-surface: #fef2f2;
      --dp-space-1: 0.25rem;
      --dp-space-2: 0.5rem;
      --dp-space-3: 0.75rem;
      --dp-space-4: 1rem;
      --dp-space-6: 1.5rem;
      --dp-space-8: 2rem;
      --dp-space-12: 3rem;
      --dp-radius-control: 0.375rem;
      --dp-radius-card: 0.75rem;
      --dp-shadow-card: 0 1px 3px rgb(15 23 42 / 10%);
  }
  ```

- Use the spacing scale for layout and component gaps; avoid arbitrary one-off spacing values. Use the control radius for buttons/inputs and the card radius for grouped surfaces.
- Keep typography readable and consistent. Use a system sans-serif stack unless a font dependency is deliberately introduced and its loading, licensing, and offline behavior are documented.
- Maintain clear contrast for text, controls, borders, and focus indicators. Meet WCAG 2.2 AA: at least 4.5:1 for normal text and 3:1 for large text and meaningful non-text controls/indicators; test actual combinations instead of relying on color names.
- Use icons only when their meaning is clear; pair unfamiliar or action-critical icons with visible text or an accessible name. Do not use emoji as the sole status indicator.
- Avoid visual effects that reduce clarity: excessive shadows, gradients, animation, tiny text, and color-only distinctions.

## Layout and Responsive Behavior

- Build mobile-first layouts that reflow without horizontal page scrolling at narrow viewports. Keep primary actions available without requiring hover.
- Use a consistent app shell: global navigation, a constrained and readable main content region, and a predictable page heading/action area. Do not create a separate navigation pattern for each page.
- On wide screens, use available space for project content while keeping line lengths readable. Avoid fixed page widths and absolute positioning for primary layout.
- Kanban boards may scroll horizontally when columns cannot fit; preserve useful column widths and make the board's scroll affordance discoverable. Keep each column's task cards readable and avoid forcing the entire page to overflow horizontally.
- On small screens, retain status and task identity first. Use a deliberate compact or horizontally scrollable board layout rather than shrinking cards until their content is unusable.
- Support browser zoom and text resizing. Do not use viewport units or fixed heights in ways that clip content or controls.

## Semantic HTML and Accessibility

- Use semantic landmarks and native elements: `header`, `nav`, `main`, `section`, headings, lists, forms, buttons, and links according to their purpose. Keep one meaningful `h1` per page and do not skip heading levels for visual sizing.
- Use links for navigation and buttons for actions. Do not make a `div`, `span`, or card clickable without keyboard semantics and an accessible name.
- Associate every form control with a visible label. Provide concise instructions and validation messages; associate field-specific errors and help text with their controls. Put an error summary near the form when multiple fields can fail.
- Preserve visible keyboard focus with a high-contrast focus indicator. All operations must work using a keyboard; do not make hover the only way to reveal an action.
- Use accessible names for icon-only controls, meaningful alternative text for informative images, and empty alternative text for decorative images.
- Announce dynamic success/error feedback with appropriate live-region semantics (for example, `role="status"` for non-urgent updates and `role="alert"` for urgent errors). Do not move focus unexpectedly after routine updates.
- Respect `prefers-reduced-motion`. Motion must be brief, non-essential, and never the only indication that content changed.
- Use tables for genuinely tabular data and lists for collections. For task status, assignment, and access warnings, include readable text in addition to visual styling.

## Blazor Components and CSS Organization

- Keep Razor components focused: markup, local presentation state, validation display, and calls to Application handlers. Keep business rules, persistence, and duplicated authorization logic out of components.
- Reuse a component when it represents a repeated interaction or visual pattern with stable inputs. Avoid both copy-pasting repeated controls and creating components for one-line markup that has no independent behavior or reuse value.
- Keep component parameters explicit and typed. Use stable keys for repeated stateful items where needed. Keep forms bound to dedicated form models with validation attributes rather than binding persistence/domain entities directly.
- Put global tokens, resets, typography, and shared layout primitives in the Web app's global CSS. Prefer component-scoped `.razor.css` for styles owned by one component. Do not scatter one-off inline styles or add broad global selectors that unintentionally affect unrelated components.
- Use descriptive kebab-case class names that communicate the component and role (for example, `project-board`, `board-column`, `task-card`, `empty-state`). Keep selectors shallow and avoid styling based on incidental DOM nesting.
- Keep JavaScript minimal. Use Blazor and semantic browser-native controls first; any interop must have a documented need, keyboard behavior, and a graceful failure path.
- Do not add a UI framework, icon package, or font package without a concrete need and an explicit dependency review.

## Page and Component Patterns

### Navigation and hierarchy

- Identify the current Organisation/Workspace/Project context in page titles or breadcrumbs where the user could otherwise lose orientation.
- Mark the active navigation item semantically (for example, `aria-current="page"`) and provide a clear route back to the parent context.
- Keep account actions separate from project/workspace navigation and make signed-in versus signed-out options unambiguous.

### Project boards and tasks

- Give each workflow column a heading and a clearly associated task list. Preserve the fixed workflow order and use the domain's status values rather than inventing UI-only states.
- Present each task as a concise, scannable unit: title first, optional description, status/assignee context, then task actions.
- Make move/assign controls understandable out of context; include the task identity in an accessible name when a repeated button label could be ambiguous.
- Provide explicit empty states for an empty board and for an empty column when useful. Do not present inaccessible data as an empty result if the user needs to understand access was denied.
- Ensure board actions remain keyboard operable and do not depend on drag-and-drop. Drag-and-drop may only be supplemental if later added.

### Forms and feedback

- Put the primary submit action at the end of the related form and use a descriptive action label (for example, `Create Project`, not `Submit`).
- Preserve user-entered values after validation or server errors. Clear a form only after successful completion.
- Distinguish field validation, general operation errors, and success confirmation. Do not expose exception details, internal identifiers, or sensitive account data as user-facing messages.
- Disable or guard duplicate submissions when an operation is pending, and give the user a visible indication of the pending state.
- Empty, loading, success, validation, unavailable, and error states should each have intentional presentation; avoid blank regions or unexplained spinners.

## Content and Naming

- Use concise labels that describe the object or action. Button text should state the result (`Add Task`, `Move to Done`) rather than a generic event (`Click`, `Go`).
- Use sentence case. Capitalize product nouns consistently as `Organisation`, `Workspace`, `Project`, and `Task`; use lowercase generic UI terms such as “sign in” in prose.
- Format dates and times using the user's culture when displayed. Do not expose raw GUIDs, enum identifiers, or database terminology as routine user-facing content.
- Error messages should be factual and actionable without revealing whether a protected object exists to an unauthorized user.

## Review Checklist

Before merging a user-facing change, verify:

- The page works at narrow and wide viewport widths, with zoom and without hover.
- Keyboard users can reach and operate every control and can see focus at all times.
- Labels, headings, validation, status, and errors have meaningful accessible names and semantics.
- Color contrast is sufficient and no status or permission is conveyed by color alone.
- Empty, pending, success, denied/unavailable, and failure states are handled where applicable.
- Task and board data still comes from access-aware Application queries; UI presentation has not broadened visibility.
- New shared visual decisions use tokens and existing patterns rather than isolated one-off styling.