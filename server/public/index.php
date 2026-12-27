<?php
/*
 * The OpenCiv1 game server: keeps multiplayer games and passes them from player to player.
 * The devices do all the playing, the server never looks into a game. See ../README.md
 *
 * Needs PHP 7.4 or later, no database. The extensions curl and openssl are only needed for push notifications.
 */
declare(strict_types=1);

const PROTOCOL = 1;
const MAXIMUM_FILE_SIZE = 1048576;
const MAXIMUM_JSON_SIZE = 16384;
const MAXIMUM_MOVES_SIZE = 262144;   // of one turn
const KEPT_VERSIONS = 40;
const MAXIMUM_MESSAGE_LENGTH = 500;
const KEPT_MESSAGES = 300;
const DAY = 86400;
// By the length of the file: the game is open, the player has the turn, the app shows the list of games
const ACTIVITIES = [1 => 'open', 2 => 'playing', 3 => 'online'];
const MAXIMUM_LIMIT = 336;            // hours for a turn
// What newer apps can use, they also work with older servers
const FEATURES = ['limit', 'watch', 'push'];
const CODE_LETTERS = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';

$config = array_merge([
	'data' => __DIR__ . '/data',    // must not be readable from outside
	'maximum_games' => 500,
	'lobby_days' => 14,             // unused games are deleted
	'game_days' => 180,
	'finished_days' => 30,
	'maximum_failures' => 40,       // wrong codes or keys per address and hour
	'maximum_new_games' => 20,      // per address and hour
	'maximum_wrong_passwords' => 60, // per game and hour, from all addresses together
	'maximum_messages' => 600,      // per address and hour
	'push' => null,                 // ['key' => path of the .p8 file, 'key_id' => '', 'team_id' => '', 'topic' => ID of the app]
], is_file(__DIR__ . '/config.php') ? (array)(require __DIR__ . '/config.php') : []);

class ApiError extends Exception
{
	public string $type;

	public function __construct(int $status, string $type, string $message)
	{
		parent::__construct($message, $status);
		$this->type = $type;
	}
}

function send_json(array $data, int $status = 200): void
{
	http_response_code($status);
	header('Content-Type: application/json; charset=utf-8');
	echo json_encode($data, JSON_UNESCAPED_UNICODE | JSON_INVALID_UTF8_SUBSTITUTE);
}

function need_post(): void
{
	if (($_SERVER['REQUEST_METHOD'] ?? '') !== 'POST') {
		throw new ApiError(405, 'method', 'This request must be sent with POST.');
	}
}

function read_body(int $limit): string
{
	// One byte more shows that it is too long
	$body = file_get_contents('php://input', false, null, 0, $limit + 1);

	if ($body === false || strlen($body) > $limit) {
		throw new ApiError(413, 'size', 'The data is too large.');
	}

	return $body;
}

function read_json(): array
{
	$data = json_decode(read_body(MAXIMUM_JSON_SIZE), true, 8);

	if (!is_array($data)) {
		throw new ApiError(400, 'request', 'The request is damaged.');
	}

	return $data;
}

/** A short text without control characters */
function text_value($value, int $length, string $default): string
{
	if (!is_string($value) || preg_match('//u', $value) !== 1) {
		return $default;
	}

	$value = trim((string)preg_replace('/[\p{C}\s]+/u', ' ', $value));

	if (preg_match('/^.{0,' . $length . '}/us', $value, $match) === 1) {
		$value = trim($match[0]);
	}

	return $value === '' ? $default : $value;
}

function int_value($value, int $minimum, int $maximum, string $name): int
{
	if (is_string($value) && preg_match('/^-?[0-9]{1,9}$/D', $value) === 1) {
		$value = (int)$value;
	}

	if (!is_int($value) || $value < $minimum || $value > $maximum) {
		throw new ApiError(400, 'request', "The value of $name is not valid.");
	}

	return $value;
}

function query(string $name): string
{
	$value = $_GET[$name] ?? '';

	return is_string($value) ? $value : '';
}

/** Writes a new file and then replaces the old one, so an error never leaves a damaged file */
function replace_file(string $path, string $content): void
{
	$temporary = $path . '.' . bin2hex(random_bytes(6)) . '.tmp';

	if (@file_put_contents($temporary, $content) !== strlen($content) || !@rename($temporary, $path)) {
		@unlink($temporary);
		throw new RuntimeException("Can't write $path");
	}
}

function make_folder(string $path): void
{
	if (!is_dir($path) && !@mkdir($path, 0700, true) && !is_dir($path)) {
		throw new RuntimeException("Can't create $path");
	}
}

/** Counts events per address and hour. The addresses themselves are not kept */
function count_event(string $type, int $maximum, bool $add): void
{
	global $config;

	$folder = $config['data'] . '/limits';
	make_folder($folder);

	$hour = intdiv(time(), 3600);
	$path = $folder . '/' . $type . '-' . $hour . '-' . substr(hash('sha256', $hour . '|' . ($_SERVER['REMOTE_ADDR'] ?? '')), 0, 24);
	$count = is_file($path) ? (int)@filesize($path) : 0;

	if ($count >= $maximum) {
		throw new ApiError(429, 'busy', 'Too many attempts. Please try again in an hour.');
	}

	if ($add) {
		@file_put_contents($path, '.', FILE_APPEND | LOCK_EX);
	}
}

/** Deletes the games nobody has used for a long time */
function clean_up(): void
{
	global $config;

	foreach (glob($config['data'] . '/limits/*') ?: [] as $path) {
		if ((int)@filemtime($path) < time() - 7200) {
			@unlink($path);
		}
	}

	foreach (glob($config['data'] . '/games/*', GLOB_ONLYDIR) ?: [] as $folder) {
		$state = json_decode((string)@file_get_contents($folder . '/game.json'), true);
		$status = is_array($state) ? $state['status'] : 'lobby';
		$days = $status === 'playing' ? $config['game_days'] : ($status === 'finished' ? $config['finished_days'] : $config['lobby_days']);
		$updated = is_array($state) ? (int)$state['updated'] : (int)@filemtime($folder);

		if ($updated < time() - $days * DAY) {
			delete_game($folder);
		}
	}
}

function delete_game(string $folder): void
{
	foreach (glob($folder . '/*') ?: [] as $path) {
		@unlink($path);
	}

	@rmdir($folder);
}

/** A game whose files are locked while the request is running */
class Game
{
	public string $folder;
	public array $state;
	/** @var resource|null */
	private $lock = null;
	private ?array $chat = null;

	public static function folder(string $code): string
	{
		global $config;

		return $config['data'] . '/games/' . $code;
	}

	public static function open(string $code): Game
	{
		global $config;

		$code = strtoupper(str_replace(['-', ' '], '', $code));
		count_event('failure', $config['maximum_failures'], false);

		$game = new Game();
		$game->folder = self::folder($code);

		if (preg_match('/^([' . CODE_LETTERS . ']{4}|[' . CODE_LETTERS . ']{8})$/D', $code) !== 1 || !is_file($game->folder . '/game.json')) {
			count_event('failure', $config['maximum_failures'], true);
			throw new ApiError(404, 'game', 'There is no game with this code.');
		}

		$game->lock();
		$state = json_decode((string)@file_get_contents($game->folder . '/game.json'), true);

		if (!is_array($state)) {
			throw new ApiError(404, 'game', 'There is no game with this code.');
		}

		$game->state = $state;

		return $game;
	}

	/** The code is short if there is a password */
	public static function create(array $state): Game
	{
		$game = new Game();
		$length = $state['password'] !== '' ? 4 : 8;

		do {
			$code = '';

			for ($i = 0; $i < $length; $i++) {
				$code .= CODE_LETTERS[random_int(0, strlen(CODE_LETTERS) - 1)];
			}

			$game->folder = self::folder($code);
		} while (is_dir($game->folder));

		make_folder($game->folder);
		$game->lock();
		$game->state = ['code' => $code] + $state;

		return $game;
	}

	private function lock(): void
	{
		$this->lock = @fopen($this->folder . '/lock', 'c') ?: null;

		if ($this->lock === null || !flock($this->lock, LOCK_EX)) {
			throw new RuntimeException("Can't lock {$this->folder}");
		}
	}

	public function save(): void
	{
		$this->state['revision']++;
		$this->state['updated'] = time();
		replace_file($this->folder . '/game.json', (string)json_encode($this->state, JSON_UNESCAPED_UNICODE | JSON_THROW_ON_ERROR));
	}

	/** Games from older apps have no password, but a longer code */
	public function check_password($password): void
	{
		global $config;

		$hash = $this->state['password'] ?? '';

		if ($hash === '') {
			return;
		}

		$path = $this->folder . '/wrong-' . intdiv(time(), 3600);

		if (is_file($path) && (int)@filesize($path) >= $config['maximum_wrong_passwords']) {
			throw new ApiError(429, 'busy', 'Too many wrong passwords for this game. Please try again in an hour.');
		}

		if (!is_string($password) || $password === '') {
			throw new ApiError(403, 'password', 'This game needs a password. Ask the player who created it.');
		}

		if (!password_verify($password, $hash)) {
			@file_put_contents($path, '.', FILE_APPEND);
			count_event('failure', $config['maximum_failures'], true);
			throw new ApiError(403, 'password', 'The password is wrong.');
		}
	}

	/** Whether the request has the code for watching. Somebody who only watches can't change anything */
	private function watching(): bool
	{
		$key = $_SERVER['HTTP_X_WATCH_KEY'] ?? '';
		$watch = $this->state['watch'] ?? '';

		return is_string($key) && $watch !== '' && hash_equals($watch, strtoupper($key));
	}

	/** Returns the index of the player who sent the request, or -1 for somebody who watches */
	public function viewer(): int
	{
		return $this->watching() ? -1 : $this->member();
	}

	/** Returns the index of the player who sent the request */
	public function member(): int
	{
		global $config;

		$hash = hash('sha256', (string)($_SERVER['HTTP_X_PLAYER_KEY'] ?? ''));

		foreach ($this->state['players'] as $index => $player) {
			if (hash_equals($player['key'], $hash)) {
				return $index;
			}
		}

		count_event('failure', $config['maximum_failures'], true);
		throw new ApiError(403, 'key', 'You are not a player of this game.');
	}

	/**
	 * Returns the index of the player whose device continues the game, or -1.
	 * The next one does it for a player who has left, the computer plays for the one who left
	 */
	public function actor(): int
	{
		if ($this->state['status'] !== 'playing') {
			return -1;
		}

		$players = array_filter($this->state['players'], function ($player) { return !$player['left']; });

		uasort($players, function ($a, $b) { return $a['id'] <=> $b['id']; });

		foreach ($players as $index => $player) {
			if ($player['id'] >= $this->state['current']) {
				return $index;
			}
		}

		return array_key_first($players) ?? -1;
	}

	public function describe(int $member): array
	{
		$actor = $this->actor();
		$state = $this->state;
		$state['players'] = [];

		foreach ($this->state['players'] as $index => $player) {
			$seen = $this->folder . '/seen-' . $player['id'];
			$known = is_file($seen);
			$state['players'][] = [
				'seen' => $known ? (int)@filemtime($seen) : 0,
				'activity' => ACTIVITIES[$known ? (int)@filesize($seen) : 1] ?? 'open',
				'id' => $player['id'], 'nation' => $player['nation'], 'name' => $player['name'], 'left' => $player['left'],
				'host' => $index === $this->state['host'], 'you' => $index === $member, 'actor' => $index === $actor
			];
		}

		unset($state['host'], $state['submission'], $state['password']);
		$state['limit'] = $this->state['limit'] ?? 0;
		$state['overdue'] = $this->overdue();
		// Only the host gives it to others
		$state['watch'] = $member >= 0 && $member === $this->state['host'] ? ($this->state['watch'] ?? '') : '';

		if ($member >= 0) {
			$messages = $this->messages($member, 0);
			$state['chat'] = $messages ? end($messages)['id'] : 0;
		}

		$state['time'] = time();
		$state['moves'] = $this->moves_size($state['version']);

		return $state;
	}

	/** The others don't have to wait any longer for the player who has the turn */
	public function overdue(): bool
	{
		$limit = $this->state['limit'] ?? 0;

		return $limit > 0 && $this->state['status'] === 'playing' && time() - $this->state['turnstarted'] >= $limit * 3600;
	}

	public function push_path(int $id): string
	{
		return $this->folder . '/push-' . $id . '.json';
	}

	public function moves_path(int $version): string
	{
		return $this->folder . '/' . $version . '.moves';
	}

	public function moves_size(int $version): int
	{
		$path = $this->moves_path($version);
		clearstatcache(true, $path);

		return is_file($path) ? (int)@filesize($path) : 0;
	}

	/** Remembers when a player had the game open, for the others. It isn't a change of the game */
	public function seen(int $member, string $activity): void
	{
		$length = array_search($activity, ACTIVITIES, true);

		if ($length !== false) {
			$path = $this->folder . '/seen-' . $this->state['players'][$member]['id'];
			@file_put_contents($path, str_repeat('.', $length));
			clearstatcache(true, $path);
		}
	}

	private function read_chat(): array
	{
		if ($this->chat === null) {
			$chat = json_decode((string)@file_get_contents($this->folder . '/chat.json'), true);
			$this->chat = is_array($chat) ? $chat : ['next' => 1, 'messages' => []];
		}

		return $this->chat;
	}

	private function write_chat(array $chat): void
	{
		$this->chat = $chat;
		replace_file($this->folder . '/chat.json', (string)json_encode($chat, JSON_UNESCAPED_UNICODE | JSON_THROW_ON_ERROR));
	}

	/** The messages after an id which this player may read. Messages to one player are only for the two of them */
	public function messages(int $member, int $after): array
	{
		$id = $this->state['players'][$member]['id'];
		$result = [];

		foreach ($this->read_chat()['messages'] as $message) {
			if ($message['id'] > $after && ($message['to'] === 0 || $message['to'] === $id || $message['from'] === $id)) {
				unset($message['submission']);
				$result[] = $message;
			}
		}

		return $result;
	}

	/** It isn't a change of the game, so the revision stays the same. Returns false for a repeated message */
	public function add_message(int $member, int $to, string $text, string $submission): bool
	{
		$player = $this->state['players'][$member];
		$chat = $this->read_chat();

		foreach ($chat['messages'] as $message) {
			// The answer to the first attempt was lost
			if ($submission !== '' && $message['from'] === $player['id'] && $message['submission'] === $submission) {
				return false;
			}
		}

		$chat['messages'][] = [
			'id' => $chat['next']++, 'from' => $player['id'], 'to' => $to, 'name' => $player['name'], 'time' => time(), 'text' => $text, 'submission' => $submission
		];
		$chat['messages'] = array_slice($chat['messages'], -KEPT_MESSAGES);
		$this->write_chat($chat);

		return true;
	}

	/** Somebody else can get the place of a player who leaves before the start, but not the messages */
	public function remove_messages(int $id): void
	{
		$chat = $this->read_chat();
		$count = count($chat['messages']);
		$chat['messages'] = array_values(array_filter($chat['messages'], function ($message) use ($id) { return $message['from'] !== $id && $message['to'] !== $id; }));

		if (count($chat['messages']) !== $count) {
			$this->write_chat($chat);
		}
	}

	public function add_player(array $data): string
	{
		$nation = int_value($data['nation'] ?? null, 1, 15, 'nation');
		$id = $nation & 7;

		if ($id === 0) {
			throw new ApiError(400, 'request', 'This nation does not exist.');
		}

		foreach ($this->state['players'] as $player) {
			if ($player['id'] === $id) {
				throw new ApiError(409, 'nation', 'Another player already has this nation or its partner. Please choose another one.');
			}
		}

		$key = bin2hex(random_bytes(24));

		$this->state['players'][] = [
			'id' => $id, 'nation' => $nation, 'name' => text_value($data['player'] ?? null, 13, 'Player ' . (count($this->state['players']) + 1)),
			'left' => false, 'key' => hash('sha256', $key)
		];

		return $key;
	}

	/** Stores the next version of the game */
	public function add_file(string $file): void
	{
		if (strncmp($file, 'OCIVMP', 6) !== 0) {
			throw new ApiError(400, 'request', 'This is not a multiplayer game.');
		}

		$this->state['version']++;
		replace_file($this->folder . '/' . $this->state['version'] . '.bin', $file);
		// Somebody can still be watching the end of the last turn
		@unlink($this->moves_path($this->state['version'] - 3));
		// The first one stays too
		$old = $this->state['version'] - KEPT_VERSIONS;

		if ($old > 1) {
			@unlink($this->folder . '/' . $old . '.bin');
		}
	}

	/** Reads what the server has to know about the new version from the address */
	public function read_progress(): void
	{
		$finished = query('finished') === '1';

		$this->state['current'] = int_value(query('next'), 0, 7, 'next');
		$this->state['turn'] = int_value(query('turn'), 0, 10000, 'turn');
		$this->state['year'] = int_value(query('year'), -10000, 10000, 'year');
		$this->state['turnstarted'] = time();

		if ($finished) {
			$this->state['status'] = 'finished';
			$this->state['result'] = text_value(query('result'), 200, '');
		}
	}
}

function handle(string $action): void
{
	global $config;

	switch ($action) {
		case 'info':
			send_json(['service' => 'OpenCiv1', 'protocol' => PROTOCOL, 'features' => FEATURES]);
			break;

		case 'create':
			need_post();
			count_event('new', $config['maximum_new_games'], true);
			make_folder($config['data'] . '/games');
			clean_up();

			if (count(glob($config['data'] . '/games/*', GLOB_ONLYDIR) ?: []) >= $config['maximum_games']) {
				throw new ApiError(503, 'full', 'The server has no room for another game.');
			}

			$data = read_json();
			$civilizations = int_value($data['civilizations'] ?? null, 2, 7, 'civilizations');
			$password = $data['password'] ?? '';

			if (!is_string($password) || ($password !== '' && (strlen($password) < 4 || strlen($password) > 72))) {
				throw new ApiError(400, 'request', 'The password must have at least 4 characters.');
			}

			$state = [
				'name' => text_value($data['name'] ?? null, 40, 'Game'), 'status' => 'lobby', 'revision' => 0, 'version' => 0,
				'difficulty' => int_value($data['difficulty'] ?? null, 0, 4, 'difficulty'), 'civilizations' => $civilizations,
				'map' => text_value($data['map'] ?? null, 60, 'Random'),
				'limit' => int_value($data['limit'] ?? 0, 0, MAXIMUM_LIMIT, 'limit'), 'watch' => '',
				'current' => 0, 'turn' => 0, 'year' => -4000, 'result' => '', 'created' => time(), 'updated' => time(), 'turnstarted' => time(),
				'host' => 0, 'submission' => '', 'password' => $password === '' ? '' : password_hash($password, PASSWORD_DEFAULT), 'players' => []
			];
			// Nothing is created if the player isn't valid
			$check = new Game();
			$check->state = $state;
			$check->add_player($data);

			$game = Game::create($state);
			$key = $game->add_player($data);
			$game->save();
			send_json(['key' => $key, 'game' => $game->describe(0)]);
			break;

		case 'join':
			need_post();
			$data = read_json();
			$game = Game::open(query('code'));
			$game->check_password($data['password'] ?? '');

			if ($game->state['status'] !== 'lobby') {
				throw new ApiError(409, 'started', 'This game has already started.');
			}

			if (count($game->state['players']) >= $game->state['civilizations']) {
				throw new ApiError(409, 'full', 'This game has no free place.');
			}

			$key = $game->add_player($data);
			$game->save();
			send_json(['key' => $key, 'game' => $game->describe(count($game->state['players']) - 1)]);
			break;

		case 'look':
			// What somebody with the code can see before joining. The password is sent with POST
			$password = ($_SERVER['REQUEST_METHOD'] ?? '') === 'POST' ? (read_json()['password'] ?? '') : '';
			$game = Game::open(query('code'));
			$game->check_password($password);
			send_json(['game' => $game->describe(-1)]);
			break;

		case 'state':
			$game = Game::open(query('code'));
			$member = $game->viewer();

			if ($member >= 0) {
				$game->seen($member, query('activity'));
			}

			send_json(['game' => $game->describe($member)]);
			break;

		case 'file':
			$game = Game::open(query('code'));
			$game->viewer();
			$version = int_value(query('version'), 1, 999999999, 'version');
			$path = $game->folder . '/' . $version . '.bin';

			if ($version > $game->state['version'] || !is_file($path)) {
				throw new ApiError(404, 'version', 'This version of the game does not exist any more.');
			}

			header('Content-Type: application/octet-stream');
			header('Content-Length: ' . filesize($path));
			readfile($path);
			break;

		case 'moves':
			// What happens during a turn, for the players who are watching. It is also in the next version
			if (($_SERVER['REQUEST_METHOD'] ?? '') === 'POST') {
				$moves = read_body(MAXIMUM_JSON_SIZE);
				$game = Game::open(query('code'));
				$member = $game->member();
				$version = int_value(query('version'), 1, 999999999, 'version');

				if ($member !== $game->actor() || $version !== $game->state['version']) {
					throw new ApiError(409, 'turn', 'It is not your turn.');
				}

				if ($game->moves_size($version) + strlen($moves) <= MAXIMUM_MOVES_SIZE) {
					@file_put_contents($game->moves_path($version), $moves, FILE_APPEND);
				}

				send_json(['game' => $game->describe($member)]);
				break;
			}

			$game = Game::open(query('code'));
			$game->viewer();
			$version = int_value(query('version'), 1, 999999999, 'version');
			$start = int_value(query('start'), 0, MAXIMUM_MOVES_SIZE, 'start');
			$path = $game->moves_path($version);
			header('Content-Type: application/octet-stream');
			echo is_file($path) ? (string)@file_get_contents($path, false, null, $start) : '';
			break;

		case 'chat':
			// GET returns the messages after an id, POST adds one first
			$data = ($_SERVER['REQUEST_METHOD'] ?? '') === 'POST' ? read_json() : null;
			$game = Game::open(query('code'));
			$member = $game->member();

			if ($data !== null) {
				$to = int_value($data['to'] ?? 0, 0, 7, 'to');
				$text = text_value($data['text'] ?? null, MAXIMUM_MESSAGE_LENGTH, '');

				if ($game->state['players'][$member]['left']) {
					throw new ApiError(403, 'left', 'You have left this game.');
				}

				if ($text === '') {
					throw new ApiError(400, 'request', 'The message is empty.');
				}

				if ($to !== 0) {
					$found = array_filter($game->state['players'], function ($player) use ($to) { return $player['id'] === $to && !$player['left']; });

					if (!$found || $to === $game->state['players'][$member]['id']) {
						throw new ApiError(409, 'player', 'This player is not in the game any more.');
					}
				}

				count_event('message', $config['maximum_messages'], true);

				if ($game->add_message($member, $to, $text, text_value($data['submission'] ?? null, 64, ''))) {
					foreach ($game->state['players'] as $index => $player) {
						if ($index !== $member && !$player['left'] && ($to === 0 || $to === $player['id'])) {
							// The text is only for the players, not for Apple
							prepare_push($game, $player['id'], 'New message from ' . $game->state['players'][$member]['name'] . '.');
						}
					}
				}
			}

			send_json(['messages' => $game->messages($member, int_value(query('after'), 0, 999999999, 'after'))]);
			break;

		case 'start':
			need_post();
			$file = read_body(MAXIMUM_FILE_SIZE);
			$game = Game::open(query('code'));
			$member = $game->member();
			$submission = text_value(query('submission'), 64, '');

			// The answer to the first attempt was lost
			if ($submission !== '' && $submission === $game->state['submission']) {
				send_json(['game' => $game->describe($member)]);
				break;
			}

			if ($member !== $game->state['host']) {
				throw new ApiError(403, 'host', 'Only the player who created the game can start it.');
			}

			if ($game->state['status'] !== 'lobby') {
				throw new ApiError(409, 'started', 'This game has already started.');
			}

			// Somebody could have joined or left while the world was created
			if (int_value(query('revision'), 0, 999999999, 'revision') !== $game->state['revision']) {
				throw new ApiError(409, 'changed', 'The players have changed. Please start the game again.');
			}

			$game->state['status'] = 'playing';
			$game->read_progress();
			$game->add_file($file);
			$game->state['submission'] = $submission;
			$game->save();
			push_turn($game, $member);
			send_json(['game' => $game->describe($member)]);
			break;

		case 'turn':
			need_post();
			$file = read_body(MAXIMUM_FILE_SIZE);
			$game = Game::open(query('code'));
			$member = $game->member();
			$submission = text_value(query('submission'), 64, '');

			if ($submission !== '' && $submission === $game->state['submission']) {
				send_json(['game' => $game->describe($member)]);
				break;
			}

			// The computer has played for somebody who took too long
			$skip = query('skip') === '1' && $game->overdue() && !$game->state['players'][$member]['left'];

			if ($member !== $game->actor() && !$skip) {
				throw new ApiError(409, 'turn', 'It is not your turn.');
			}

			if (int_value(query('version'), 1, 999999999, 'version') !== $game->state['version']) {
				throw new ApiError(409, 'version', 'The game has continued in the meantime.');
			}

			$game->read_progress();
			$game->add_file($file);
			$game->state['submission'] = $submission;
			$game->save();
			push_turn($game, $member);
			send_json(['game' => $game->describe($member)]);
			break;

		case 'leave':
			need_post();
			$game = Game::open(query('code'));
			$member = $game->member();

			if ($game->state['status'] === 'lobby') {
				if ($member === $game->state['host']) {
					delete_game($game->folder);
				} else {
					@unlink($game->folder . '/seen-' . $game->state['players'][$member]['id']);
					@unlink($game->push_path($game->state['players'][$member]['id']));
					$game->remove_messages($game->state['players'][$member]['id']);
					array_splice($game->state['players'], $member, 1);
					$game->save();
				}
			} else {
				remove_player($game, $member);
			}

			send_json(['left' => true]);
			break;

		case 'delete':
			// For everybody, also while the game is running
			need_post();
			$game = Game::open(query('code'));

			if ($game->member() !== $game->state['host']) {
				throw new ApiError(403, 'host', 'Only the player who created the game can delete it for everybody.');
			}

			delete_game($game->folder);
			send_json(['deleted' => true]);
			break;

		case 'watch':
			// The code for people who only watch. A new one makes the old one useless
			need_post();
			$game = Game::open(query('code'));
			$member = $game->member();

			if ($member !== $game->state['host']) {
				throw new ApiError(403, 'host', 'Only the player who created the game can invite others to watch.');
			}

			$game->state['watch'] = '';

			for ($i = 0; $i < 8 && query('off') !== '1'; $i++) {
				$game->state['watch'] .= CODE_LETTERS[random_int(0, strlen(CODE_LETTERS) - 1)];
			}

			$game->save();
			send_json(['game' => $game->describe($member)]);
			break;

		case 'push':
			// Where the player gets notifications, nothing to stop them
			need_post();
			$data = read_json();
			$game = Game::open(query('code'));
			$path = $game->push_path($game->state['players'][$game->member()]['id']);
			$token = $data['token'] ?? '';

			if ($token === '') {
				@unlink($path);
			} elseif (is_string($token) && preg_match('/^[0-9a-f]{64,200}$/D', $token) === 1) {
				replace_file($path, (string)json_encode(['token' => $token, 'sandbox' => ($data['sandbox'] ?? false) === true]));
			} else {
				throw new ApiError(400, 'request', 'The device is not valid.');
			}

			send_json(['push' => $token !== '' && $config['push'] !== null]);
			break;

		case 'replace':
			need_post();
			$game = Game::open(query('code'));
			$member = $game->member();
			$id = int_value(query('player'), 1, 7, 'player');

			// The others can do it too when somebody doesn't play for a week
			if ($member !== $game->state['host'] && time() - $game->state['turnstarted'] < 7 * DAY) {
				throw new ApiError(403, 'host', 'Only the player who created the game can do this during the first week of a turn.');
			}

			foreach ($game->state['players'] as $index => $player) {
				if ($player['id'] === $id && $index !== $member && $game->state['status'] === 'playing') {
					remove_player($game, $index);
				}
			}

			send_json(['game' => $game->describe($member)]);
			break;

		default:
			throw new ApiError(404, 'action', 'This request does not exist.');
	}
}

/** Tells the next player about the turn, or everybody about the end of the game */
function push_turn(Game $game, int $member): void
{
	$finished = $game->state['status'] === 'finished';
	$actor = $game->actor();

	foreach ($game->state['players'] as $index => $player) {
		if ($index !== $member && !$player['left'] && ($finished || $index === $actor)) {
			prepare_push($game, $player['id'], $finished ? 'The game is finished.' : "It's your turn.");
		}
	}
}

$pushes = [];

/** It's sent when the answer is on its way, nobody waits for Apple */
function prepare_push(Game $game, int $id, string $text): void
{
	global $config, $pushes;

	$path = $game->push_path($id);
	$device = $config['push'] !== null && is_file($path) ? json_decode((string)@file_get_contents($path), true) : null;

	if (is_array($device)) {
		$pushes[] = ['path' => $path, 'device' => $device, 'code' => $game->state['code'], 'title' => $game->state['name'], 'text' => $text];
	}
}

function base64_url(string $data): string
{
	return rtrim(strtr(base64_encode($data), '+/', '-_'), '=');
}

/** The proof for Apple that this server belongs to the app. It must be used for a while */
function push_authorization(array $push): string
{
	global $config;

	$path = $config['data'] . '/push-authorization.json';
	$stored = json_decode((string)@file_get_contents($path), true);

	if (is_array($stored) && $stored['time'] > time() - 2400 && $stored['key'] === $push['key_id']) {
		return $stored['value'];
	}

	$value = base64_url((string)json_encode(['alg' => 'ES256', 'kid' => $push['key_id']])) . '.' . base64_url((string)json_encode(['iss' => $push['team_id'], 'iat' => time()]));
	$key = openssl_pkey_get_private((string)@file_get_contents($push['key']));

	if ($key === false || !openssl_sign($value, $signature, $key, OPENSSL_ALGO_SHA256)) {
		throw new RuntimeException("The key for push notifications doesn't work");
	}

	$value .= '.' . base64_url(raw_signature($signature));
	replace_file($path, (string)json_encode(['time' => time(), 'key' => $push['key_id'], 'value' => $value]));

	return $value;
}

/** OpenSSL gives two numbers in a structure, Apple wants 32 bytes for each of them */
function raw_signature(string $der): string
{
	$position = 2;
	$result = '';

	for ($i = 0; $i < 2; $i++) {
		$length = ord($der[$position + 1]);
		$result .= str_pad(ltrim(substr($der, $position + 2, $length), "\0"), 32, "\0", STR_PAD_LEFT);
		$position += 2 + $length;
	}

	return $result;
}

function send_pushes(): void
{
	global $config, $pushes;

	if (count($pushes) === 0) {
		return;
	}

	if (function_exists('fastcgi_finish_request')) {
		fastcgi_finish_request();
	} elseif (function_exists('litespeed_finish_request')) {
		litespeed_finish_request();
	}

	$push = $config['push'];
	$authorization = push_authorization($push);

	foreach ($pushes as $item) {
		$host = $push['server'] ?? ($item['device']['sandbox'] ? 'https://api.sandbox.push.apple.com' : 'https://api.push.apple.com');
		$request = curl_init($host . '/3/device/' . $item['device']['token']);
		curl_setopt_array($request, [
			CURLOPT_HTTP_VERSION => CURL_HTTP_VERSION_2_0, CURLOPT_POST => true, CURLOPT_RETURNTRANSFER => true, CURLOPT_CONNECTTIMEOUT => 3, CURLOPT_TIMEOUT => 6,
			CURLOPT_HTTPHEADER => ['authorization: bearer ' . $authorization, 'apns-topic: ' . $push['topic'], 'apns-push-type: alert', 'apns-collapse-id: ' . $item['code'], 'apns-expiration: ' . (time() + 3 * DAY)],
			CURLOPT_POSTFIELDS => json_encode(['aps' => ['alert' => ['title' => $item['title'], 'body' => $item['text']], 'sound' => 'default', 'thread-id' => $item['code']], 'code' => $item['code']], JSON_UNESCAPED_UNICODE)
		]);
		$answer = curl_exec($request);
		$status = (int)curl_getinfo($request, CURLINFO_RESPONSE_CODE);

		if ($status === 410 || ($status === 400 && strpos((string)$answer, 'BadDeviceToken') !== false)) {
			// The app was removed from the device
			@unlink($item['path']);
		} elseif ($status !== 200) {
			error_log("OpenCiv1: push notification: $status " . ($answer === false ? curl_error($request) : $answer));
		}
	}
}

function remove_player(Game $game, int $index): void
{
	if ($game->state['players'][$index]['left']) {
		return;
	}

	$waiting = $index === $game->actor();
	$game->state['players'][$index]['left'] = true;
	$others = array_filter($game->state['players'], function ($player) { return !$player['left']; });

	if (count($others) === 0) {
		delete_game($game->folder);
		return;
	}

	if ($index === $game->state['host']) {
		$game->state['host'] = array_key_first($others);
	}

	$game->save();

	if ($waiting) {
		push_turn($game, $index);
	}
}

ini_set('display_errors', '0');
header('Cache-Control: no-store');
header('X-Content-Type-Options: nosniff');

try {
	$action = query('action');

	if ($action === '') {
		header('Content-Type: text/html; charset=utf-8');
		echo '<!DOCTYPE html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>OpenCiv1</title>',
			'<body style="font:18px system-ui;background:#0e0e12;color:#ddd;text-align:center;padding-top:20vh"><h1>OpenCiv1</h1><p>The game server is running. Join a game with its code in the app.</p>';
	} else {
		handle($action);

		try {
			send_pushes();
		} catch (Throwable $e) {
			// The answer is already complete
			error_log('OpenCiv1: ' . $e->getMessage());
		}
	}
} catch (ApiError $e) {
	send_json(['error' => $e->type, 'message' => $e->getMessage()], $e->getCode());
} catch (Throwable $e) {
	error_log('OpenCiv1: ' . $e->getMessage());
	send_json(['error' => 'server', 'message' => 'The server has a problem. Please try again later.'], 500);
}
