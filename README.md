# Huginn

Huginn is a system for building agents that perform automated tasks for you online. They can read the web, watch for events, and take actions on your behalf. Huginn's Agents create and consume events, propagating them along a directed graph.

## Getting Started

### Run with Docker Compose (Recommended)

Start the web app, background worker, and MySQL database:

```bash
docker compose -f docker/single-process/docker-compose.yml up -d
```

Or build from the local source:

```bash
docker compose -f docker/single-process/develop.yml up -d --build
```

Open [http://localhost:3000/](http://localhost:3000/) and log in with username `admin` and the generated password printed in the `web` container logs (`docker compose -f docker/single-process/docker-compose.yml logs web`), or set `SEED_PASSWORD` to choose your own.

### Local Development

1. Copy `.env.example` to `.env` and update `APP_SECRET_TOKEN`.
2. Ensure Ruby (see `mise.toml`), Node.js, and MySQL or PostgreSQL are installed.
3. Install dependencies:
   ```bash
   bundle install
   npm install
   ```
4. Set up the database:
   ```bash
   bundle exec rake db:create
   bundle exec rake db:migrate
   bundle exec rake db:seed
   ```
5. Start the server and worker:
   ```bash
   bundle exec foreman start
   ```

## Credits & Attribution

This repository is based on the official **[Huginn](https://github.com/huginn/huginn)** project:

- **Upstream Repository:** [https://github.com/huginn/huginn](https://github.com/huginn/huginn)
- **Original Creator:** [Andrew Cantino (@cantino)](https://github.com/cantino)
- **Maintainer:** [Akinori Musha (@knu)](https://github.com/knu)
- **Contributors:** [Huginn Contributors](https://github.com/huginn/huginn/graphs/contributors)

## License

Huginn is provided under the [MIT License](LICENSE).
