# Release

Ein Tag `v*` startet [release.yml](.github/workflows/release.yml): Tests, Publish, Selbsttest, Zip, `SHA256SUMS.txt`, GitHub Release. Das Tag gibt josy1024 frei.

1. `main` ist grün und enthält alles, was mitsoll
2. Version wählen: neue Funktion = zweite Stelle (0.6.0), nur Fixes = dritte (0.5.1)
3. `<Version>` in `Directory.Build.props` setzen. Das Zip bekommt seine Version vom Tag, lokale Builds von hier, beide müssen gleich sein
4. Im [CHANGELOG](CHANGELOG.md) aus "Unreleased" den Abschnitt `v0.6.0 – TT.MM.JJJJ` machen, darüber ein neues leeres "Unreleased"
5. Erledigtes aus der [ROADMAP](ROADMAP.md) nehmen, Stand oben in der [SPEC](docs/SPEC.md) anpassen
6. Commit `Version 0.6.0` auf `main`, dann das Tag:

```powershell
git tag -a v0.6.0 -m "Version 0.6.0"
```

```powershell
git push origin v0.6.0
```

7. Prüfen: Lauf grün, am Release hängen `JsonConfigEditor-0.6.0-win-x64.zip` und `SHA256SUMS.txt`

## Danach: Apps nachziehen

Diese Apps haben Version und SHA256 fest eingetragen. Ohne Nachziehen bleiben sie auf der alten Version:

* [audiosynth](https://github.com/josy1024/audiosynth)
* [PraxisRecorder](https://github.com/josy1024/audiorecord2text)

Asset-Namen nicht ändern: Beide bauen die Download-URL aus der Version zusammen.
