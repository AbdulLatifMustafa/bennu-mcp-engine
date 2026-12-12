use crate::utils::{sanitize, execute_command};

pub fn handle(untrusted: String) {
    let clean = sanitize(untrusted);
    if clean.len() > 0 {
        execute_command(clean);
    }
}
