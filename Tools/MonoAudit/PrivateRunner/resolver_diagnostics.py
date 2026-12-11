"""Extract approved assembly names from Unity resolver diagnostics."""
from collections import Counter
import re

# Full identities are checked before being included. Unlisted names are collapsed.
ASSEMBLIES = {
    "Assembly-CSharp", "Assembly-CSharp-firstpass", "Ookii.Dialogs",
    "System.Windows.Forms", "System.Drawing", "System", "System.Core",
    "mscorlib", "netstandard", "UnityEditor", "UnityEditor.CoreModule",
    "UnityEngine", "UnityEngine.CoreModule", "UnityEngine.UI",
    "Unity.InputSystem", "Unity.TextMeshPro", "Unity.RenderPipelines.Universal",
    "Unity.RenderPipelines.Universal.Runtime", "Unity.RenderPipelines.Core.Runtime",
    "Unity.Burst", "com.rlabrecque.steamworks.net", "Unity.RenderPipelines.ShaderGraph.ShaderGraphLibrary",
    "Unity.Collections", "Mono.Cecil", "Unity.Mathematics",
}
HEADER = re.compile(
    r"Assembly\s+['\"]([^'\"]+)['\"]\s+will not be loaded due to errors"
    r"|Error (?:processing|while processing) assembly\s*[: ]\s*['\"]([^'\"]+)['\"]",
    re.IGNORECASE,
)
REFERENCE = re.compile(
    r"(?P<kind>unable to resolve reference|failed to resolve assembly|"
    r"could not load file or assembly|cannot resolve dependency)"
    r"\s*:?\s*['\"](?P<name>[^'\"]+)['\"]",
    re.IGNORECASE,
)
SOURCE = re.compile(
    r"(?:referenced by|requested by|while processing(?: assembly)?|from assembly)"
    r"\s*[: ]\s*['\"]([^'\"]+)['\"]", re.IGNORECASE
)


def approved_name(text, unknown):
    if not text:
        return unknown
    identity = text.split(",", 1)[0].strip().replace("\\", "/").rsplit("/", 1)[-1]
    return (name if (name := identity.removesuffix(".dll")) in ASSEMBLIES else unknown)


def summarize_resolution(log):
    failures = Counter()
    requester = None
    remaining = 0
    for line in log.splitlines():
        header = HEADER.search(line)
        if header:
            requester = header[1] or header[2]
            remaining = 6
        elif remaining:
            remaining -= 1
            if not remaining or not line.strip():
                requester = None
        for finding in REFERENCE.finditer(line):
            explicit = SOURCE.search(line, finding.end())
            source = explicit[1] if explicit else requester
            failures[(
                approved_name(source, "unreported-or-unlisted"),
                approved_name(finding["name"], "unlisted"),
                finding["kind"].lower(),
            )] += 1
    return [
        {"requester": source, "dependency": dependency, "diagnostic": kind, "occurrences": count}
        for (source, dependency, kind), count in sorted(failures.items())
    ]
