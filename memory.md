# Project Memory - Survey Hub

This document maintains a persistent history of development, configuration decisions, and version control status for the Survey platform.

## 1. Project Overview
- **Core Stack**: ASP.NET MVC / Web API 2 (.NET Framework 4.7.2), SQL Server, Bootstrap & Vanilla CSS.
- **Roles**: User, Administrator.
- **Features**: User registration, email verification, survey submission/responses, admin analytics, and reporting dashboard.

## 2. Configuration & Security
- **Sensitive Configurations**:
  - AWS S3 keys are used for file/media assets.
  - Created a local, untracked `secrets.config` file to hold AWS credentials on developers' local machines.
  - Updated `Web.config` to load settings from `secrets.config` (`<appSettings file="secrets.config">`) with placeholders (`PLACEHOLDER_AWS_ACCESS_KEY_ID`, `PLACEHOLDER_AWS_SECRET_KEY`) for standard setups. This secures the keys from being exposed in public commits while maintaining functionality.

## 3. Git Repository & Remote Hosting (June 2026)
- **Repository Setup**: Initialized Git version control inside the workspace root.
- **Gitignore Configuration**: Formulated a tailored `.gitignore` to prevent tracking of build artifacts (`bin/`, `obj/`), Visual Studio state directories (`.vs/`), NuGet package files (`packages/`), and environment-specific credentials (`secrets.config`).
- **GitHub Integration**: Connected the local repository to the remote origin at `https://github.com/enkwinika/survey.git` and configured tracking for the main branch (`main`).
- **Initial Push**: Successfully committed and pushed the clean codebase to remote `main` without any secret exposure, repository rule violations, or data loss.
