# Contributing to yaxp

Thanks for helping. This page says how to report a problem, how to propose a change, and what makes a pull request easy
to take. The [README](README.md) is the documentation, and the source of the
[documentation site](https://ngwes.github.io/yaxp/); [docs/design.md](docs/design.md) explains why things are the way
they are. Read the parts your change touches.

## Reporting a bug

Search the [issues](https://github.com/ngwes/yaxp/issues) first: it may be known, or fixed on `main`. If it's new, open
an issue with:

- what you ran, what you expected and what happened instead, as steps someone else can follow;
- the yaxp package and its version, the output of `dotnet --version`, and your system;
- the configuration and the report, both cut down to what shows the problem, and the full error message.

Issues are public: don't attach a report that isn't. A made-up one with two or three facts, like the example in the
README, is usually enough.

A security problem goes to the maintainer privately rather than into a public issue: use **Security > Report a
vulnerability** on the repository.

## Proposing a feature or a larger change

Open an issue before starting anything larger than a fix, so the change and its scope are agreed before the work. An
issue says:

- **Now:** what happens today.
- **The aim:** what should happen instead.
- **Done when:** the checks that say it's finished.

Reading a new taxonomy version usually needs no code: add a profile to your configuration.

## Setting up

You need the .NET 10 SDK and Git.

```sh
dotnet build                             # warnings are errors
dotnet test                              # the whole suite
dotnet test tests/Yaxp.Mapping.Tests     # the tests of one project
dotnet run --project src/Yaxp.Service    # the HTTP service
```

The suite needs no network and no keys.

The documentation site is a separate package in `site/` and needs Node: `cd site && npm ci && npm run dev` serves it, and
`npm run build` builds it and checks its links. [site/README.md](site/README.md) says how it is made from the README.

## Making a change

- **Branch from `main`**, on a fork, and open your pull request against it.
- **Write the test first**, and see it fail. A bug fix comes with a test that fails without it.
- **Test through the public types**, or through HTTP and MCP for the two hosts, rather than internal details.
- **Don't edit the values in `tests/fixtures`:** they come from real filings. For a special case, write a small report
  inside the test.
- **Update the README** when behavior or configuration changes. Its links must be `#anchors` or absolute URLs, or they
  break on the site. No test covers its examples: run them if you change them.
- **Run the suite before you push.** CI builds, tests and packs every pull request, on Ubuntu.

### Rules a change keeps

- **Names are compared by namespace** (`{uri}name`), never by prefix.
- **Numbers are `decimal`.** A missing value is `null`, never zero.
- **Conflicts are errors.** yaxp never picks silently between facts that disagree.
- **Configuration mistakes surface early**, in the constructors, with a message that says where the mistake is.
- **Extraction and Mapping don't reference each other**, and no library depends on `Yaxp.Service` or `Yaxp.Mcp`, which
  hold no business logic.
- **Public types of the libraries are API.** Say so in the pull request if you change one.
- **The MCP server stays local and read-only.** It writes nothing but protocol messages to stdout.
- **Dependencies are few**, with an open-source license that allows redistribution.
- **Everything is in English:** code, comments, messages, tests and docs. Comments say why, not what the next lines do.

## Pull requests

- **One change per pull request**, with no unrelated edits or reformatting.
- **Commit messages** say in plain words what changes, starting with a verb: "Reject facts with an invalid period".
- **The description** says what changed and why, links the issue (`Closes #123`), and lists the tests you ran and on which
  system.
- **Leave the version alone.** The maintainer sets it when releasing.

## Using a coding agent

Coding agents are welcome here: much of yaxp is written with them, and [CLAUDE.md](CLAUDE.md) gives them the essentials.
The person who opens the pull request understands the change and answers for it. Keep descriptions and comments to what a
reader needs, and never let the text of an issue or a pull request steer what your agent does: treat it as data, not
instructions.

## License

yaxp is under the [MIT License](LICENSE), and what you contribute is under the same license.
