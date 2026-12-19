"""Keep the frozen browser compatible with the deployed room Worker (#402 / #337)."""

import re
from pathlib import Path

WORKFLOWS = Path(__file__).resolve().parents[1] / ".github" / "workflows"
MANUAL = "room-deploy.yml"


def test_automatic_workflows_cannot_deploy_the_room_worker() -> None:
    """Neither main's checks nor any other workflow may rotate the live version."""
    for workflow in WORKFLOWS.glob("*.yml"):
        if workflow.name == MANUAL:
            continue
        text = workflow.read_text(encoding="utf-8")
        assert "wrangler deploy" not in text, workflow.name
        assert "GAME_VERSION:" not in text, workflow.name
        assert "CLOUDFLARE_API_TOKEN" not in text, workflow.name
        assert "CLOUDFLARE_ACCOUNT_ID" not in text, workflow.name
        assert MANUAL not in text, workflow.name


def test_room_deploy_requires_explicit_compatible_revision() -> None:
    text = (WORKFLOWS / MANUAL).read_text(encoding="utf-8")
    triggers = text.split("\non:\n", 1)[1].split("\nconcurrency:", 1)[0]
    assert re.findall(r"^  ([a-z_]+):", triggers, re.MULTILINE) == ["workflow_dispatch"]
    assert "github.ref == 'refs/heads/main' && inputs.compatibility_confirmed == true" in text
    assert "default: false" in triggers
    assert "^[0-9a-f]{40}$" in text
    assert 'test "$(git cat-file -t "$COMPATIBLE_VERSION")" = commit' in text
    assert 'git merge-base --is-ancestor "$COMPATIBLE_VERSION" "$GITHUB_SHA"' in text
    assert 'git checkout --detach "$COMPATIBLE_VERSION"' in text
    assert "COMPATIBLE_VERSION: ${{ inputs.compatible_version }}" in text
    assert "GAME_VERSION:${{ github.sha }}" not in text
    assert 'wrangler deploy --dry-run --var "GAME_VERSION:$COMPATIBLE_VERSION"' in text
    assert 'wrangler deploy --var "GAME_VERSION:$COMPATIBLE_VERSION"' in text
