from models import UserData as UserInfo

def sanitize_input(raw_text: str) -> str:
    cleaned_val = raw_text.strip()
    return cleaned_val

def execute_action(action_code: str) -> None:
    target_cmd = action_code
    exec(target_cmd)
