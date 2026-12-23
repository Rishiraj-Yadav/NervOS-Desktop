"""Bridge one manually started local text API. Keep its descriptor private."""

import argparse
import getpass
import warnings

from nervos_agent.adapters import local_api_agent

if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--list",
        action="store_true",
        help="Share pairing address in this Windows session",
    )
    args = parser.parse_args()
    warnings.simplefilter("error", getpass.GetPassWarning)
    try:
        agent = local_api_agent(
            "Local Text API", getpass.getpass("Private API connection from your app: ")
        )
    except (ValueError, getpass.GetPassWarning, EOFError):
        raise SystemExit(
            "Use a private terminal and paste the full local API connection."
        ) from None
    agent.run(discoverable=args.list)
