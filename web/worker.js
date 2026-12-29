import {countWins} from './coverage.js';
self.onmessage=({data})=>self.postMessage({id:data.id,wins:countWins(data.rows)});
