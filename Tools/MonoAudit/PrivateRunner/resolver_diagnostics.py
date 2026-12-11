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
    r"(?P<kind>unable to resolve (?:reference|assembly)|failed to resolve assembly|"
    r"could not (?:load file or|resolve) assembly|cannot resolve dependency)"
    r"\s*:?\s*(?:['\"](?P<quoted>[^'\"\r\n]+)['\"]|\[?(?P<bare>\w[\w.-]{0,119}))",
    re.IGNORECASE,
)
SOURCE = re.compile(
    r"(?:referenced by|requested by|while processing(?: assembly)?|from assembly)"
    r"\s*[: ]\s*['\"]([^'\"]+)['\"]", re.IGNORECASE
)


def approved_name(text, unknown):
    if not text:
        return unknown
    identity = text.split(",", 1)[0].strip().rstrip(".").replace("\\", "/").rsplit("/", 1)[-1]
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
                approved_name(finding["quoted"] or finding["bare"], "unlisted"),
                finding["kind"].lower(),
            )] += 1
    return [
        {"requester": source, "dependency": dependency, "diagnostic": kind, "occurrences": count}
        for (source, dependency, kind), count in sorted(failures.items())
    ]


def summarize_resolution_context(log):
    """Report only frequency and allowlisted names near resolver failures."""
    marker = re.compile(
        r"failed to resolve|unable to resolve|could not resolve|could not load file or assembly|"
        r"could not find assembly|assemblyresolutionexception|unresolved assembly",
        re.IGNORECASE,
    )
    lines = log.splitlines()
    matches = [index for index, line in enumerate(lines) if marker.search(line)]
    found = Counter()
    exact = re.compile(
        r"(?<![\w.-])(?:" + "|".join(map(re.escape, sorted(ASSEMBLIES, key=len, reverse=True)))
        + r")(?:\.dll)?(?![\w-]|\.[\w-])"
    )
    for index in matches:
        context = " ".join(lines[max(0, index - 2):index + 3])
        found.update({match.group().removesuffix(".dll") for match in exact.finditer(context)})
    return {"matchCount": len(matches), "nearbyApprovedNames": dict(sorted(found.items()))}
