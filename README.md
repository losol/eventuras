# Eventuras knowledge management system

** Open Source Knowledge Stack and Event Management **

[![License: GPL v3](https://img.shields.io/badge/License-GPLv3-blue.svg)](LICENSE)

**Eventuras** is a complete open-source platform for content, knowledge, event and course management, built with modern technologies and best practices. The project provides a robust backend API, a responsive Next.js frontend, and a set of reusable libraries — all brought together in a modern monorepo architecture.

---

## ✨ Key Features

### 🚀 **Apps: Core Products**

- **`apps/api`** — .NET Core REST API for event management
  - Complete event and registration system
  - User management with roles and access control
  - Payment integration and certificate generation
  - OpenAPI/Swagger documentation
- **`apps/web`** — Next.js frontend for customers and administrators
  - Modern React-based user interface
  - Server-side rendering (SSR) for optimal performance
  - Separate interfaces for participants and organizers
  - Internationalization with next-intl
- **`apps/conductor`** — Messaging gateway for Discord, Matrix and WhatsApp

### 📚 **Libs: Reusable Libraries**

A powerful collection of shared libraries powering the Eventuras ecosystem:

- **`@eventuras/event-sdk`** — TypeScript SDK for API integration
- **`@eventuras/smartform`** — Intelligent form system with validation
- **`@eventuras/scribo-markdown`** — Markdown editor
- **`@eventuras/ratio-ui`** — UI components and design system
- **`@eventuras/fides-auth`** — Authentication and authorization
- **`@eventuras/markdown`** — Markdown processing and rendering
- And more…

---

## 🏗️ Architecture

Eventuras is built as a **monorepo** with Turborepo and npm workspaces:

```
eventuras/
├── apps/               # Main applications
│   ├── api/            # .NET Core backend
│   ├── web/            # Next.js frontend
│   └── conductor/      # Messaging gateway
├── libs/               # Shared libraries
│   ├── sdk/            # TypeScript API client
│   ├── smartform/      # Form system
│   ├── ratio-ui/       # UI components
│   └── ...             # More reusable packages
└── docs/               # Documentation
```

**Technology stack:**
- **Backend:** Node, .NET Core, C#, Entity Framework Core, PostgreSQL
- **Frontend:** Next.js 15, React 19, TypeScript 5.9
- **Styling:** Tailwind CSS 4, React Aria Components
- **State Management:** XState 5
- **Testing:** Playwright, Storybook
- **CI/CD:** GitHub Actions, Docker

---

## 🚀 Getting Started

### Run it locally

**Prerequisites:** [Docker](https://docs.docker.com/get-docker/), the .NET 11 SDK, Node.js 24, pnpm and the [Aspire CLI](https://aspire.dev/).

```bash
# Clone the repository
git clone https://github.com/losol/eventuras.git
cd eventuras

# Install dependencies and build the packages web uses
pnpm install
pnpm turbo run build --filter='@eventuras/web^...'

# Settings for the local login (development values only)
cat > apps/web/.env <<EOF
OIDC_CLIENT_ID=web
OIDC_CLIENT_SECRET=dev-web-secret
SESSION_SECRET=$(openssl rand -hex 32)
LOGOUT_URL_REDIRECT=https://eventuras-web.dev.localhost
ORGANIZATION_ID=1
DEFAULT_LOCALE=en-US
EOF

# Start the whole stack
aspire start
```

Log in as `admin@example.com`. The one-time code arrives in Mailpit. If the browser or the login complains about the
certificate, run `dotnet dev-certs https --trust` once.

The applications will be available at
- **Web**: `https://eventuras-web.dev.localhost`
- **API**: `https://eventuras-api.dev.localhost`
- **Mailpit** (login codes and other mail): `https://eventuras-mail.dev.localhost`


## 📖 Documentation
- **Docs**: Take a look at the `docs` folder
- **API Documentation:** Available at `/swagger` when the backend is running
- **AI agents:** [AGENTS.md](AGENTS.md) covers project-wide rules and the agent team. Area rules are in
  [apps/api](apps/api/AGENTS.md), [apps/web](apps/web/AGENTS.md) and [tests/e2e](tests/e2e/AGENTS.md).
  Claude Code subagents and skills are in [.claude/](.claude/).

---

## 📦 Release Process

Eventuras uses [Changesets](https://github.com/changesets/changesets) for version management and automated deployments.

### Creating a Release

**In feature branches:**
```bash
# 1. Make your changes
# 2. Create a changeset describing your changes
pnpm changeset

# 3. Commit and create PR
git add .
git commit -m "feat: your feature"
git push
```

**After PR is merged to main:**
```bash
# 1. Switch to main and pull latest
git checkout main
git pull

# 2. Run the release command (this does everything automatically)
pnpm release
```

The `pnpm release` command will:
- ✅ Bump package versions based on accumulated changesets
- ✅ Update CHANGELOGs
- ✅ Commit version changes
- ✅ Create git tags
- ✅ Push to GitHub
- ✅ Trigger automated deployments

### Automated Deployments

- `@eventuras/api@*` tags → Deploy API to Azure
- `@eventuras/web@*` tags → Deploy web app to Vercel (prod-1 and prod-2)

**Note:** The packages `@eventuras/api`, `@eventuras/web`, and `@eventuras/event-sdk` have linked versions — they always bump together to the same version number.

---

## 🤝 Contributing

Contributions are welcome! Eventuras is open source, and we appreciate all forms of contributions — from bug fixes to new features.

See our [Contributing Guide](CONTRIBUTING.md) for detailed guidelines.

---

## 📜 License

This project is licensed under the [GNU General Public License v3.0](LICENSE).

**In short:**
- ✅ You may use, modify, and distribute the code
- ✅ Commercial use is permitted
- ⚠️ Changes must also be open source under GPL-3.0
- ⚠️ You must include the license and copyright notices

---

## 🙏 Acknowledgments

Eventuras is developed and maintained by [Losol AS](https://losol.no) and a dedicated community of contributors.

**Built with:** .NET, Next.js, PostgreSQL, React, TypeScript, Tailwind CSS, and many fantastic open-source libraries.

---

## 📬 Contact & Support

- **Issues:** [GitHub Issues](https://github.com/losol/eventuras/issues)
- **Discussions:** [GitHub Discussions](https://github.com/losol/eventuras/discussions)

---

Made with ❤️ to knowledge sharing. 

