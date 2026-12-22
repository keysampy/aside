# Contributing

Bug reports and small pull requests are welcome.

- **Bugs:** say what you did, what you expected and what happened, plus your dictation app and Discord's language.
- **Code:** run `.\build.ps1` first; it builds and runs the tests. If you change when Aside mutes or unmutes, add a test
  for it in `tests\Tests.cs`.
- **Compiler:** the one that ships with Windows only knows C# 5, so no `?.`, `$"..."` or `nameof`.
- **Bigger ideas:** open an issue before you build it, so your time isn't wasted.
