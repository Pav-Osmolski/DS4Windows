"""Text contracts shared by the language pack validator and offline translator."""
import re

FORMAT = re.compile(r"(?<!\{)\{\d+(?:\s*,\s*-?\d+)?(?::[^{}]*)?\}(?!\})")
# Older callers use case-sensitive String.Replace, including spaces in names.
# Avoid matching multiplication, *ABC examples and file wildcards.
LEGACY = re.compile(r"\*[A-Za-z][A-Za-z0-9_]*(?: [A-Za-z0-9_]+)*\*")
WILDCARD = re.compile(r"\*\.(?:[A-Za-z0-9]+|\*)")
FILENAME = re.compile(
    r"(?<![A-Za-z0-9_.-])[A-Za-z0-9_-]+(?:\.[A-Za-z0-9_-]+)*\."
    r"(?:exe|sys|zip|txt|log|xml|dll|ini|cmd|json|ico|png|bat|msi|config|ps1)"
    r"(?![A-Za-z0-9_]|\.[A-Za-z0-9])", re.I | re.ASCII)


def slots(text):
    return sorted(FORMAT.findall(text) + LEGACY.findall(text))


def filenames_intact(source, value):
    # Windows file names are case insensitive. Translated sentences can mention
    # the same file fewer times. Permit adjoining non-Latin letters.
    expected = {name.lower() for name in FILENAME.findall(source)}
    actual = {name.lower() for name in FILENAME.findall(value)}
    return expected <= actual and sorted(WILDCARD.findall(source.lower())) == sorted(WILDCARD.findall(value.lower()))


def boundaries(text):
    """Spaces and line breaks at the edges are part of composed messages."""
    return text[:len(text) - len(text.lstrip())], text[len(text.rstrip()):]
