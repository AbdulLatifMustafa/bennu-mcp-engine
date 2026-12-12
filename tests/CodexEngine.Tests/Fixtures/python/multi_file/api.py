from utils import sanitize_input, execute_action

def handle_request(untrusted_payload: str) -> None:
    safe_data = sanitize_input(untrusted_payload)
    if len(safe_data) > 0:
        execute_action(safe_data)
