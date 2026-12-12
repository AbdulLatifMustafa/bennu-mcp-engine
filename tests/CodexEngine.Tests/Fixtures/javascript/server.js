const express = require('express');
const app = express();

app.post('/api/users', (req, res) => {
    const userInput = req.body.username;
    const query = "SELECT * FROM users WHERE username = '" + userInput + "'";
    db.query(query, (err, result) => {
        res.json(result);
    });
});
